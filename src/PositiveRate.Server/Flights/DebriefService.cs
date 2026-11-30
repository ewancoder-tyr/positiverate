using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>
/// A recording as it is looked at afterwards, with every sitting that continued it as one.
/// <see cref="FlightReplay"/> is given the samples and knows nothing of recordings; the grade, the marks, and the exercise are added here.
/// </summary>
public sealed class DebriefService(IAttemptStore store, IFlightStore flights, AttemptSamples samples, CourseLibrary library, RecordingChains chains)
{
    public AttemptDetail Detail(string userId, string attemptId)
    {
        var recording = chains.Containing(userId, attemptId);
        var first = recording.First;
        var flown = new FlightReplay(recording.Finished ? recording.Samples(samples.For) : []);
        var focus = library.SpecOf(first)?.Focus ?? [];
        var aircraft = flights.ListFlights(userId).FirstOrDefault(f => f.Id == recording.Last.FlightId)?.Aircraft;
        return new AttemptDetail(
            first.Id, first.CourseId, first.ExerciseId, recording.Finished ? AttemptStatus.Finished : first.Status, first.StartedAt, recording.Last.FinishedAt, first.StartSimS, recording.Last.FlightId, aircraft,
            recording.Grade, recording.Marks, recording.Grade is { } grade ? Marks.Summarize(grade, recording.Marks) : null,
            flown.Fields(),
            flown.Charts([.. focus.Select(f => f.Field)]),
            recording.Grade is { } graded ? TriesToRead.Of(graded) : [],
            recording.Sittings.Count,
            recording.Sittings.All(samples.Kept));
    }

    public IReadOnlyList<SeriesPoint> Series(string userId, string attemptId, string field)
    {
        var series = TelemetryField.Find(field) ?? throw new InvalidRequestException("Unknown field.");
        return Flown(userId, attemptId).Series(series);
    }

    public IReadOnlyList<ReplaySample> Replay(string userId, string attemptId) =>
        Flown(userId, attemptId).Path();

    /// <summary>Every sitting on one timeline.</summary>
    private FlightReplay Flown(string userId, string attemptId) => new(chains.Containing(userId, attemptId).Samples(samples.For));

    /// <summary>A waiver set to false is removed; the other kinds keep their yes or no.</summary>
    public MarksResponse SetMark(string userId, string attemptId, Mark mark)
    {
        var recording = chains.Containing(userId, attemptId);
        var spec = library.SpecOf(recording.First);
        if (recording.Grade is not { } grade || spec is null || !Marks.Allows(grade, spec, mark))
        {
            throw new InvalidRequestException(mark.Kind switch
            {
                MarkKind.Waiver => "Only a failed check can be counted as passed.",
                MarkKind.Manual => "That check isn't marked by hand.",
                _ => "Unknown observation.",
            });
        }

        // The mark is kept with the sitting that holds the try it was made on.
        var (sitting, stored) = recording.Stored(mark);
        if (mark.Kind == MarkKind.Waiver && !mark.Value) store.RemoveMark(sitting.Id, stored);
        else store.SetMark(sitting.Id, stored);

        var marks = chains.Containing(userId, attemptId).Marks;
        return new MarksResponse(marks, Marks.Summarize(grade, marks));
    }
}
