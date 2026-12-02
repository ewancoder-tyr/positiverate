using PositiveRate.Protocol;

namespace PositiveRate.Grader.Tests;

/// <summary>One of our courses as the grader's tests see it: its variables, its opening tasks, and its exercises, read as the school reads them.</summary>
public sealed class TestCourse
{
    public TestCourse(string id)
    {
        Id = id;
        Variables = Open("variables.json", CourseVariables.Read);
        Entries = Open("entries.json", (stream, name) =>
        {
            using var resolved = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Variables.Resolve(stream, name)));
            return SyllabusJson.ReadEntries(resolved, name);
        });
        Specs = typeof(TestCourse).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith($"courses/{id}/exercises/", StringComparison.Ordinal))
            .Select(n => Open(n[$"courses/{id}/".Length..], (stream, name) => SyllabusJson.Read(Variables.Resolve(stream, name), name, Entries)))
            .ToDictionary(s => s.ExerciseId);
    }

    public string Id { get; }

    /// <summary>The course's variables, put into every file as it is read, as the school does.</summary>
    public CourseVariables Variables { get; }

    /// <summary>The shared opening tasks an exercise of the course can start from.</summary>
    public IReadOnlyDictionary<string, TaskSpec> Entries { get; }

    public IReadOnlyDictionary<string, ExerciseSpec> Specs { get; }

    /// <summary>Everything that is flown and graded as one try: each part of each exercise.</summary>
    public IEnumerable<ExerciseSpec> Units => Specs.Values.SelectMany(s => s.Parts.Select(p => s.ForPart(p.Id)));

    private T Open<T>(string file, Func<Stream, string, T> read)
    {
        var name = $"courses/{Id}/{file}";
        using var stream = typeof(TestCourse).Assembly.GetManifestResourceStream(name)!;
        return read(stream, name);
    }
}

/// <summary>
/// Every exercise of our courses, as the tests see it. An exercise's id means something only within its course, so each course is read separately;
/// what is named without a course is the first one's, C172 PPL: First Solo.
/// </summary>
public static class TestSyllabus
{
    /// <summary>C172 PPL: First Solo, stages 1 to 7 and the Practice drills.</summary>
    public static readonly TestCourse Main = new("positive-rate-ppl");

    /// <summary>C172 PPL: Advanced, unfinished and kept in <c>drafts/</c>.</summary>
    public static readonly TestCourse Advanced = new("positive-rate-ppl-advanced");

    /// <summary>C172 PPL: Extreme conditions: the short field, the engine failure after takeoff, and the crosswind landing.</summary>
    public static readonly TestCourse Extreme = new("positive-rate-ppl-extreme");

    /// <summary>Our courses. A new one is embedded in the project file and added here.</summary>
    /// <summary>C172 PPL: Visual navigation: ground operations, from the cold cockpit to the shutdown.</summary>
    public static readonly TestCourse Navigation = new("positive-rate-ppl-navigation");

    /// <summary>C172 IFR: Instrument flying: level flight, turns, climbs, descents, and slow flight by the panel alone, the autopilot, an IFR route, the ILS, holds, the VOR approach, and the RNAV approach to LNAV and to LPV minimums.</summary>
    public static readonly TestCourse Instrument = new("positive-rate-ifr");

    public static readonly IReadOnlyList<TestCourse> OurCourses = [Main, Navigation, Instrument, Extreme, Advanced];

    public static CourseVariables Variables => Main.Variables;

    public static IReadOnlyDictionary<string, TaskSpec> Entries => Main.Entries;

    public static IReadOnlyDictionary<string, ExerciseSpec> Specs => Main.Specs;

    /// <summary>Every exercise of every one of our courses, for a test that holds of them all.</summary>
    public static IEnumerable<ExerciseSpec> AllSpecs => OurCourses.SelectMany(course => course.Specs.Values);

    /// <summary>A recording's tries when all are at one part of the exercise, the first unless one is named: the first try, then one at each of the later times.</summary>
    public static IReadOnlyList<TryStart> Tries(ExerciseSpec spec, IEnumerable<double> later, string? part = null) =>
        [new TryStart(double.MinValue, part ?? spec.Parts[0].Id), .. later.Select(t => new TryStart(t, part ?? spec.Parts[0].Id))];

    /// <summary>Everything that is flown and graded as one try: each part of each exercise, of every one of our courses.</summary>
    public static IEnumerable<ExerciseSpec> Units => OurCourses.SelectMany(course => course.Units);

    /// <summary>One part of an exercise, as the grader sees it while that part is flown.</summary>
    public static ExerciseSpec Part(string exercise, string part) => Specs[exercise].ForPart(part);
    /// <summary>
    /// The student holding the state the opening established through the ungraded pause before the first call:
    /// the flight from the given moment on comes that much later, and the sample just before it is held meanwhile.
    /// </summary>
    public static List<TelemetrySample> HeldThroughPause(IEnumerable<TelemetrySample> flight, double at)
    {
        var all = flight.ToList();
        var i = all.FindIndex(s => s.SimTimeS >= at);
        var held = all[i - 1];
        var pause = GradingRun.OpeningPauseSeconds;
        return
        [
            .. all.Take(i),
            .. Enumerable.Range(1, (int)(pause * 10)).Select(k => held with { SimTimeS = held.SimTimeS + k * 0.1 }),
            .. all.Skip(i).Select(s => s with { SimTimeS = s.SimTimeS + pause }),
        ];
    }
}
