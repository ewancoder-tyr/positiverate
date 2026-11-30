using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// CourseId is the course last voiced, null when none was since the school started.
/// Done counts the lines made so far of Total. Message says how it ended; Failed says it ended on an error.
/// </summary>
public sealed record VoicingState(string? CourseId, bool Running, int Total, int Done, string? Message = null, bool Failed = false);

/// <summary>
/// Voices a course with this computer's Piper: speaks the lines that have no fallback audio into the course's fallback folder
/// (<see cref="LineAudio.FallbackFolder"/>). Piper is only ever a fallback: what it makes must never be heard before a recording,
/// including one made later, so it is never written into a voice of the course.
/// A line a voice says gets fallback audio too: another voice may be chosen, or none.
/// One course at a time, in the background, a few lines at a go so the page can show progress and stop it.
/// It is not started while an exercise is recorded and stops when one begins: Piper takes every core, and the sim needs them.
/// It also stops when the course is replaced or removed under it.
/// A course in a read-only folder is first copied into the folder the school writes (<see cref="CourseInstaller.WritableAsync"/>).
/// </summary>
public sealed class PiperVoicing(CourseLibrary library, SpeechService speech, PiperSetup piper, LiveFlights live, CourseFolderGate gate, CourseInstaller installer, IConfiguration config, IWebHostEnvironment env) : IDisposable
{
    /// <summary>How many lines one run of Piper speaks: enough that loading the voice is not most of the work, few enough that progress moves.</summary>
    private const int AtATime = 20;

    private readonly string _work = Path.Combine(Path.GetFullPath(config["Storage:DataDir"]!, env.ContentRootPath), "speech");
    private readonly Lock _lock = new();
    private VoicingState _state = new(null, false, 0, 0);
    private CancellationTokenSource? _stop;

    public VoicingState State
    {
        get
        {
            lock (_lock) return _state;
        }
    }

    public void Dispose()
    {
        // A school that closes leaves no Piper running behind it.
        _stop?.Cancel();
        _stop?.Dispose();
    }

    /// <summary>
    /// Speaks the lines with no audio at all into the course's fallback folder. A voice is never touched.
    /// Returns the state it starts in; the work goes on in the background.
    /// </summary>
    /// <exception cref="ConflictException">An exercise is being recorded, a course is being voiced already, or Piper is not on this computer.</exception>
    public async Task<VoicingState> StartAsync(string courseId, CancellationToken ct)
    {
        library.Require(courseId);
        if (live.AnyRecording) throw new ConflictException("End the exercise in progress before voicing a course: Piper takes the whole processor.");
        if (piper.Voicing is not { } speaker) throw new ConflictException(piper.Status.Problem ?? "Piper is not available.");
        if (State.Running) throw new ConflictException("A course is being voiced already. Wait for it, or stop it.");

        var course = await installer.WritableAsync(courseId, ct);

        // Asked with no voice: what a line sounds like where no voice of the course says it.
        var lines = CourseLines.Of(course, EngineLines.All)
            .Where(line => speech.SourceOf(line.Text, null, course.Id).Kind is SoundKinds.None or SoundKinds.Piper)
            .Select(line => line.Text).Distinct(StringComparer.Ordinal).ToList();
        CancellationToken stop;
        lock (_lock)
        {
            if (_state.Running) throw new ConflictException("A course is being voiced already. Wait for it, or stop it.");

            _stop?.Dispose();
            _stop = new CancellationTokenSource();
            stop = _stop.Token;
            _state = new VoicingState(courseId, true, lines.Count, 0);
        }

        _ = Task.Run(() => RunAsync(course, lines, speaker, stop), CancellationToken.None);
        return State;
    }

    /// <summary>What was made so far stays.</summary>
    public VoicingState Stop()
    {
        lock (_lock) _stop?.Cancel();
        return State;
    }

    private async Task RunAsync(CoursePackage course, List<string> lines, PiperSpeaker speaker, CancellationToken stop)
    {
        var work = Path.Combine(_work, "voicing-" + Guid.NewGuid().ToString("N"));
        var done = 0;
        try
        {
            Directory.CreateDirectory(work);
            foreach (var some in lines.Chunk(AtATime))
            {
                stop.ThrowIfCancellationRequested();
                if (live.AnyRecording)
                {
                    End(course.Id, lines.Count, done, $"Stopped after {done} of {lines.Count} lines: an exercise is being recorded.");
                    return;
                }

                var spoken = some.Select(text => new LineToSpeak(text, Path.Combine(work, LineAudio.FileName(text) + LineAudio.Extension))).ToList();
                await speaker.SpeakAsync(spoken, stop);
                using (await gate.EnterAsync(stop))
                {
                    // The files go into the folder the course was read from, and only while that course is still the one installed there.
                    if (library.Find(course.Id) is not { } now || now.Folder != course.Folder || now.Manifest.Version != course.Manifest.Version)
                    {
                        End(course.Id, lines.Count, done, $"Stopped after {done} of {lines.Count} lines: the course was replaced or removed.", failed: true);
                        return;
                    }

                    var folder = Path.Combine(course.Folder, LineAudio.FallbackFolder);
                    Directory.CreateDirectory(folder);
                    foreach (var line in spoken) CourseVoice.Put(folder, Path.GetFileNameWithoutExtension(line.File), partial => File.Copy(line.File, partial, true));
                }

                foreach (var line in spoken) File.Delete(line.File);
                done += some.Length;
                lock (_lock) _state = _state with { Done = done };
            }

            End(course.Id, lines.Count, done, lines.Count == 0 ? "Every line has a sound already. Nothing was made." : done == 1 ? "Made the audio of 1 line." : $"Made the audio of {done} lines.");
        }
        catch (OperationCanceledException)
        {
            End(course.Id, lines.Count, done, $"Stopped after {done} of {lines.Count} lines.");
        }
        // Anything else too: a job that dies without ending would read as running until the school restarts.
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            End(course.Id, lines.Count, done, $"Stopped after {done} of {lines.Count} lines: {e.Message}", failed: true);
        }
        finally
        {
            try
            {
                if (Directory.Exists(work)) Directory.Delete(work, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private void End(string courseId, int total, int done, string message, bool failed = false)
    {
        lock (_lock) _state = new VoicingState(courseId, false, total, done, message, failed);
    }
}
