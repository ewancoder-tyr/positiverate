using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// Pins the grader's complete output on real hand-flown recordings, so a restructuring can't change a grade unnoticed.
/// Every recording is graded against every exercise of every one of our courses: most pairs make no sense as flying, but they reach far more of the grader.
/// A pinned grade is named by the recording, the course, and the exercise, since an exercise's id means something only within its course.
/// After an intended change, run the tests with UPDATE_SNAPSHOTS=1 and review the diff of tests/fixtures.
/// </summary>
public class GradeSnapshotTests
{
    /// <summary>Part is the part of the exercise that was flown, for an exercise in parts. Course is the course the exercise is in, when it is not the first.</summary>
    private sealed record Fixture(string Name, string ExerciseId, List<StepSkip> Skips, List<double> TryStarts, string? Part = null, string? Course = null)
    {
        public TestCourse InCourse => TestSyllabus.OurCourses.Single(course => course.Id == (Course ?? TestSyllabus.Main.Id));
    }

    private static readonly string Root = FindRoot();
    private static readonly string Recordings = Path.Combine(Root, "tests", "fixtures", "recordings");
    private static readonly string HashFile = Path.Combine(Root, "tests", "fixtures", "grade-hashes.json");
    private static readonly string GradeDir = Path.Combine(Root, "tests", "fixtures", "grades");
    private static readonly JsonSerializerOptions Indented = new(ProtocolInfo.Json) { WriteIndented = true };
    private static readonly Strictness Strict = new("Strict", new Dictionary<string, double>
    {
        ["altitude"] = 0.7, ["speed"] = 0.7, ["attitude"] = 0.7, ["heading"] = 0.7, ["smoothness"] = 0.7, ["duration"] = 0.7,
    });

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PositiveRate.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static List<TelemetrySample> Read(string name)
    {
        using var gzip = new GZipStream(File.OpenRead(Path.Combine(Recordings, name + ".jsonl.gz")), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        var samples = new List<TelemetrySample>();
        while (reader.ReadLine() is { } line) samples.Add(JsonSerializer.Deserialize<TelemetrySample>(line, ProtocolInfo.Json)!);
        return samples;
    }

    private static string Hash(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16];

    /// <summary>Following a flight sample by sample must give, at every moment, exactly the grade of the recording so far.</summary>
    [Fact]
    public void Live_grading_matches_grading_the_recording_so_far()
    {
        var fixtures = JsonSerializer.Deserialize<List<Fixture>>(File.ReadAllText(Path.Combine(Recordings, "index.json")), ProtocolInfo.Json)!;

        foreach (var fixture in fixtures)
        {
            var samples = Read(fixture.Name);
            var own = fixture.InCourse.Specs[fixture.ExerciseId];
            var spec = own.ForPart(fixture.Part ?? own.Parts[0].Id);
            var live = new GradingRun(spec, Strictness.Standard, fixture.Skips);
            for (var i = 0; i < samples.Count; i++)
            {
                live.Add(samples[i]);
                if (i % 7 != 0 && i != samples.Count - 1) continue;

                var whole = ExerciseGrader.Grade(samples.GetRange(0, i + 1), spec, Strictness.Standard, fixture.Skips);
                Assert.True(
                    JsonSerializer.Serialize(whole, ProtocolInfo.Json) == JsonSerializer.Serialize(live.Result(), ProtocolInfo.Json),
                    $"{fixture.Name} differs after {i + 1} samples.");
            }
        }
    }

    [Fact]
    public void Grades_of_recorded_flights_are_unchanged()
    {
        var update = Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1";
        var fixtures = JsonSerializer.Deserialize<List<Fixture>>(File.ReadAllText(Path.Combine(Recordings, "index.json")), ProtocolInfo.Json)!;
        var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var own = new Dictionary<string, string>();

        foreach (var fixture in fixtures)
        {
            var samples = Read(fixture.Name);
            var middle = samples[samples.Count / 2].SimTimeS;
            foreach (var course in TestSyllabus.OurCourses)
            {
                foreach (var spec in course.Specs.Values.OrderBy(s => s.ExerciseId, StringComparer.Ordinal))
                {
                    var flown = course == fixture.InCourse && spec.ExerciseId == fixture.ExerciseId;
                    var name = $"{fixture.Name}|{course.Id}|{spec.ExerciseId}";
                    var grade = RecordingGrader.Grade(samples, spec, Strictness.Standard, fixture.Skips, TestSyllabus.Tries(spec, fixture.TryStarts, flown ? fixture.Part : null));
                    var json = JsonSerializer.Serialize(grade, Indented);
                    hashes[name] = Hash(json);
                    if (!flown) continue;

                    own[fixture.Name] = json;
                    var strict = RecordingGrader.Grade(samples, spec, Strict, fixture.Skips, TestSyllabus.Tries(spec, fixture.TryStarts, fixture.Part));
                    hashes[$"{name}|strict"] = Hash(JsonSerializer.Serialize(strict, Indented));
                    var split = RecordingGrader.Grade(samples, spec, Strictness.Standard, fixture.Skips, TestSyllabus.Tries(spec, [middle], fixture.Part));
                    hashes[$"{name}|two-tries"] = Hash(JsonSerializer.Serialize(split, Indented));
                }
            }
        }

        if (update)
        {
            Directory.CreateDirectory(GradeDir);
            File.WriteAllText(HashFile, JsonSerializer.Serialize(hashes, Indented) + "\n");
            foreach (var (name, json) in own) File.WriteAllText(Path.Combine(GradeDir, name + ".json"), json + "\n");
            return;
        }

        foreach (var (name, json) in own)
            Assert.Equal(File.ReadAllText(Path.Combine(GradeDir, name + ".json")).TrimEnd(), json);

        var expected = JsonSerializer.Deserialize<SortedDictionary<string, string>>(File.ReadAllText(HashFile))!;
        var changed = hashes.Where(h => expected.GetValueOrDefault(h.Key) != h.Value).Select(h => h.Key)
            .Concat(expected.Keys.Where(k => !hashes.ContainsKey(k))).ToList();
        Assert.True(changed.Count == 0, $"{changed.Count} grades changed, for example: {string.Join(", ", changed.Take(10))}");
    }
}
