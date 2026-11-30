using PositiveRate.Grader;

namespace PositiveRate.Server;

public sealed record DrillTry(double Score, DateTimeOffset At);

/// <summary>
/// One part of a practice lesson. Form is the average of the latest tries: best never goes down, form does when the student gets rusty.
/// History holds every try that counts, oldest first.
/// </summary>
public sealed record DrillStanding(string ExerciseId, string PartId, double? Best, DateTimeOffset? BestAt, int Tries, double? Form, double? Latest, IReadOnlyList<DrillTry> History);

/// <summary>Score is the average of the best of every part, Form the average of their form. A part never flown counts as zero in both.</summary>
public sealed record SkillStanding(string SkillId, double Score, IReadOnlyList<DrillStanding> Drills, double Form);

/// <summary>
/// The student's scores in precision practice, worked out from their recordings on every request.
/// Nothing is stored, so deleting or regrading a recording shows at once.
/// </summary>
public sealed class PracticeService(RecordingChains chains, CourseLibrary library)
{
    /// <summary>How many of the latest tries make a drill's form.</summary>
    public const int FormTries = 5;

    public IReadOnlyList<SkillStanding> Standing(string userId, string courseId)
    {
        var course = library.Require(courseId);
        return course.Curriculum.Course.Practice.Select(skill =>
        {
            var drills = skill.Lessons.Select(course.Find).OfType<ExerciseSpec>().SelectMany(spec => Drills(userId, courseId, spec)).ToList();
            return new SkillStanding(skill.Id, Average(drills.Select(d => d.Best ?? 0)), drills, Average(drills.Select(d => d.Form ?? 0)));
        }).ToList();
    }

    private static double Average(IEnumerable<double> values)
    {
        var list = values.ToList();
        return list.Count == 0 ? 0 : Rounding.ToTenth(list.Average());
    }

    private IEnumerable<DrillStanding> Drills(string userId, string courseId, ExerciseSpec spec)
    {
        var tries = chains.Of(userId, courseId, spec.ExerciseId)
            .SelectMany(recording => (recording.Grade?.Tries ?? []).Select(t => (
                t.PartId,
                // The sim clock of a try, counted from the start of the recording: close enough to order the tries and to date them.
                At: recording.First.StartedAt + TimeSpan.FromSeconds(Math.Max(0, t.StartS - recording.First.StartSimS)),
                Score: Precision.Of(spec.ForPart(t.PartId), t.Grade))))
            .Where(t => t.Score is not null)
            .OrderBy(t => t.At)
            .ToList();
        return spec.Parts.Select(part =>
        {
            var own = tries.Where(t => t.PartId == part.Id).Select(t => new DrillTry(t.Score!.Value, t.At)).ToList();
            var best = own.OrderByDescending(t => t.Score).FirstOrDefault();
            double? form = own.Count == 0 ? null : Rounding.ToTenth(own.TakeLast(FormTries).Average(t => t.Score));
            return new DrillStanding(spec.ExerciseId, part.Id, best?.Score, best?.At, own.Count, form, own.Count == 0 ? null : own[^1].Score, own);
        });
    }
}
