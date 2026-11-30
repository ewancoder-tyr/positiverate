using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>Something the instructor says.</summary>
/// <param name="Number">Only goes up within a flight, so a client can tell which prompts it has already given.</param>
/// <param name="Press">The student's presses before it was said: a line from before a press is not worth finishing.</param>
/// <param name="InFull">Heard to its end, such as how a try went: a newer line waits for it instead of cutting it off.</param>
/// <param name="Cue">Names a missed target: it never cuts off an instruction, and is dropped when one is still to be said.</param>
public sealed record Prompt(int Number, string Text, int Press, bool InFull = false, bool Cue = false);

/// <summary>One flight at a moment. Version goes up whenever any of it has changed.</summary>
/// <param name="Failure">Set only when a system could not be failed or repaired for the recording.</param>
public sealed record SessionSnapshot(int Version, TelemetrySample? Last, SetUpResultMessage? SetUp, LiveAttempt? Attempt, IReadOnlyList<Prompt> Prompts, int Press, WeatherResultMessage? Weather = null, FailureResultMessage? Failure = null, StartFlightResultMessage? StartFlight = null);

/// <summary>
/// All live state of one flight. Live state is keyed by flight, so many students can fly at once.
/// The connector's samples and the student's requests arrive on different threads, so every member takes the session's lock:
/// nothing outside reaches the state without it.
/// </summary>
public sealed class FlightSession(Flight flight, FlightRecorder recorder, Func<ServerMessage, Task> sendToConnector, IAttemptStore attempts, TimeProvider clock)
{
    private const int PromptsKept = 20;

    /// <summary>Clients are told about new readings once a second, not at every sample.</summary>
    private const int NotifyEverySamples = 10;
    private const string NotRunning = "That recording isn't running.";

    private readonly Lock _sync = new();
    private readonly List<Prompt> _prompts = [];
    private readonly FuelWatch _fuel = new();
    private int _promptNumber;
    /// <summary>How many times the student has pressed something that changes what the instructor is talking about.</summary>
    private int _press;
    private int _version;
    private TelemetrySample? _last;
    private ActiveAttempt? _active;
    private bool _ended;
    private SetUpResultMessage? _lastSetUp;
    private WeatherResultMessage? _lastWeather;
    private FailureResultMessage? _lastFailure;
    private StartFlightResultMessage? _lastStartFlight;

    /// <summary>The systems the recording in progress has failed, to repair when its try ends.</summary>
    private readonly List<SimSystem> _failed = [];

    public Flight Flight { get; } = flight;

    public bool IsRecording
    {
        get
        {
            lock (_sync) return _active is not null;
        }
    }

    public void Take(TelemetrySample sample)
    {
        lock (_sync)
        {
            recorder.Take(sample);
            _last = sample;
            if (recorder.Unflushed % NotifyEverySamples == 0) _version++;
            if (_fuel.IsDue(sample)) Say(FuelWatch.Prompt);
            if (_active is not { } active) return;

            if (active.Follow(sample) is { } prompts)
            {
                foreach (var prompt in prompts) Say(prompt.Text, prompt.InFull, prompt.Cue);
                _version++;
            }

            if (active.FailuresDue() is { Count: > 0 } due) Fail(due);
            if (active.AutoEndDue(sample.SimTimeS)) Finish(active);
        }
    }

    /// <summary>Begins recording an exercise from the latest sample.</summary>
    /// <exception cref="ConflictException">A recording is already running, or no telemetry has arrived yet.</exception>
    /// <param name="lowFuelKg">Fuel on board at which the course's aircraft is down to its reserve. The flight is watched for it from here on.</param>
    /// <param name="continues">The sitting this recording continues, with the tries flown before it. Null: a new recording.</param>
    /// <param name="strictness">Its level is the mastery level to begin at.</param>
    public Attempt StartRecording(string courseId, ExerciseSpec spec, Strictness strictness, bool autoEnd, string? partId = null, (string AttemptId, IReadOnlyList<(string PartId, GradeResult Grade)> Tries)? continues = null, bool cues = false, bool climbs = false, bool repeat = false, double? lowFuelKg = null)
    {
        lock (_sync)
        {
            if (_ended) throw new ConflictException("That flight has ended. Load a flight in X-Plane first.");
            if (_active is not null) throw new ConflictException("A recording is already running.");
            if (_last is null) throw new ConflictException("Waiting for the first telemetry from X-Plane.");

            var attempt = new Attempt
            {
                Id = Guid.NewGuid().ToString("N"),
                UserId = Flight.UserId,
                FlightId = Flight.Id,
                CourseId = courseId,
                ExerciseId = spec.ExerciseId,
                StartSimS = _last.SimTimeS,
                StartedAt = clock.GetUtcNow(),
                Status = AttemptStatus.Recording,
                ContinuesId = continues?.AttemptId,
            };
            // Made first: it refuses a part the exercise doesn't have, and nothing must be stored then.
            var active = new ActiveAttempt(attempt, spec, strictness, autoEnd, partId, continues?.Tries, cues, climbs, repeat);
            attempts.AddAttempt(attempt);
            _fuel.Watch(lowFuelKg);
            _active = active;
            _lastFailure = null;
            _press++;
            _version++;
            return attempt;
        }
    }

    public void NewTry(string attemptId, string? partId = null) => WithRunning(attemptId, (active, now) =>
    {
        active.StartNextTry(now, partId);
        RepairFailed();
        _press++;
    });

    public void SetAutoEnd(string attemptId, bool enabled) => WithRunning(attemptId, (active, now) => active.SetAutoEnd(enabled, now));

    public void SetHelp(string attemptId, bool enabled) => WithRunning(attemptId, (active, _) => active.SetHelp(enabled));

    public void SkipStep(string attemptId, string taskId, string stepId) => WithRunning(attemptId, (active, now) =>
    {
        active.Skip(taskId, stepId, now);
        _press++;
    });

    public void FinishRecording(string attemptId) => WithRunning(attemptId, (active, _) =>
    {
        Finish(active);
        _press++;
    });

    /// <summary>
    /// Cancels the recording in progress: it is not graded and no trace of it is kept. The flight's telemetry stays whole,
    /// so the logged flight time is unchanged.
    /// </summary>
    public void DiscardRecording(string attemptId) => WithRunning(attemptId, (active, _) =>
    {
        attempts.DiscardAttempt(active.Attempt.Id);
        _active = null;
        RepairFailed();
        _press++;
    });

    /// <summary>The connector decides whether it will, and answers with <see cref="SetUpAnswered"/>.</summary>
    public Task AskSetUpAsync(SetUpFlightMessage place)
    {
        lock (_sync)
        {
            if (_active is { } active) Finish(active);
            _lastSetUp = null;
            _press++;
            _version++;
        }

        return sendToConnector(place);
    }

    public void SetUpAnswered(SetUpResultMessage result)
    {
        lock (_sync)
        {
            _lastSetUp = result;
            _version++;
        }
    }

    /// <summary>
    /// A recording in progress carries on: the student asked for the weather, and the wind before and after is in the telemetry.
    /// The connector answers with <see cref="WeatherAnswered"/>.
    /// </summary>
    public Task AskWeatherAsync(SetWeatherMessage weather)
    {
        lock (_sync)
        {
            _lastWeather = null;
            _version++;
        }

        return sendToConnector(weather);
    }

    public void WeatherAnswered(WeatherResultMessage result)
    {
        lock (_sync)
        {
            _lastWeather = result;
            _version++;
        }
    }

    /// <summary>
    /// A recording in progress ends first: the sim is about to load another flight. The connector decides whether it will,
    /// and answers with <see cref="StartFlightAnswered"/>.
    /// </summary>
    public Task AskStartFlightAsync(StartFlightMessage place)
    {
        lock (_sync)
        {
            if (_active is { } active) Finish(active);
            _lastStartFlight = null;
            _press++;
            _version++;
        }

        return sendToConnector(place);
    }

    public void StartFlightAnswered(StartFlightResultMessage result)
    {
        lock (_sync)
        {
            _lastStartFlight = result;
            _version++;
        }
    }

    /// <summary>The connector could not fail or repair a system.</summary>
    public void FailureAnswered(FailureResultMessage result)
    {
        lock (_sync)
        {
            _lastFailure = result;
            _version++;
        }
    }

    /// <summary>
    /// The recording in progress as it would be stored if it ended now, graded on what has been flown. Nothing is stored and it goes on.
    /// Null when nothing is being recorded.
    /// </summary>
    public Attempt? RecordingSoFar()
    {
        lock (_sync)
        {
            if (_active is not { } active) return null;

            recorder.Flush();
            return active.Attempt with
            {
                EndSimS = _last?.SimTimeS ?? active.Attempt.StartSimS,
                FinishedAt = clock.GetUtcNow(),
                Status = AttemptStatus.Finished,
                Grade = active.Grade(),
                Skips = active.Skips.ToList(),
                TryStarts = active.Tries.ToList(),
            };
        }
    }

    /// <summary>So that reading the flight's file gives everything flown so far.</summary>
    public void FlushTelemetry()
    {
        lock (_sync) recorder.Flush();
    }

    /// <summary>Called when the connector has gone.</summary>
    public void End()
    {
        lock (_sync)
        {
            _ended = true;
            try
            {
                if (_active is { } active) Finish(active);
            }
            finally
            {
                recorder.Dispose();
            }
        }
    }

    public SessionSnapshot Snapshot()
    {
        lock (_sync) return new SessionSnapshot(_version, _last, _lastSetUp, _active?.Live(_last?.SimTimeS), _prompts.ToList(), _press, _lastWeather, _lastFailure, _lastStartFlight);
    }

    /// <summary>Runs an action on the recording in progress, with the sim time of the latest sample.</summary>
    private void WithRunning(string attemptId, Action<ActiveAttempt, double> action)
    {
        lock (_sync)
        {
            // A recording only starts once a sample has arrived, so there is always a latest one here.
            if (_active is not { } active || active.Attempt.Id != attemptId || _last is null) throw new ConflictException(NotRunning);

            action(active, _last.SimTimeS);
            _version++;
        }
    }

    private void Finish(ActiveAttempt active)
    {
        // Cleared first: a grade or a write that fails must not leave the session recording for good.
        _active = null;
        try
        {
            recorder.Flush();
            attempts.FinishAttempt(active.Attempt.Id, _last?.SimTimeS ?? active.Attempt.StartSimS, clock.GetUtcNow(), active.Grade(), active.Skips, active.Tries);
        }
        finally
        {
            RepairFailed();
            _version++;
        }
    }

    /// <summary>Only a recording the student agreed failures for gets here.</summary>
    private void Fail(IReadOnlyList<SimSystem> systems)
    {
        _failed.AddRange(systems);
        Send(new FailSystemsMessage(systems));
    }

    /// <summary>Repairs only what this recording failed: a failure the student set in X-Plane stays.</summary>
    private void RepairFailed()
    {
        if (_failed.Count == 0) return;

        Send(new RepairSystemsMessage(_failed.ToList()));
        _failed.Clear();
    }

    /// <summary>Sends without waiting, from inside the lock. A connector that has gone is found out by its flight ending, not here.</summary>
    private void Send(ServerMessage message) => _ = sendToConnector(message).ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

    private void Say(string text, bool inFull = false, bool cue = false)
    {
        _prompts.Add(new Prompt(++_promptNumber, text, _press, inFull, cue));
        if (_prompts.Count > PromptsKept) _prompts.RemoveAt(0);
        _version++;
    }
}
