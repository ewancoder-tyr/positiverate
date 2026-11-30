using System.Text.Json;
using System.Text.Json.Nodes;
using PositiveRate.Grader;
using Xunit;

namespace PositiveRate.Authoring.Tests;

/// <summary>A preset writes a step and the checks that grade it. What it writes must be what the school's reader takes.</summary>
public sealed class PresetsTests : IDisposable
{
    private readonly string _course = Path.Combine(Path.GetTempPath(), "positiverate-presets-" + Guid.NewGuid().ToString("N"), "new-course");
    private readonly Presets _presets = new();

    public PresetsTests() => CourseTemplate.WriteTo(_course);

    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_course)!, recursive: true);

    public static TheoryData<string> Ids => [.. new Presets().All.Select(p => p.Id)];

    private static Dictionary<string, string> Starts(PresetInfo preset) => preset.Inputs.ToDictionary(i => i.Name, i => i.Start);

    [Fact]
    public void There_are_presets_and_each_says_what_it_makes_and_asks_for()
    {
        Assert.NotEmpty(_presets.All);
        Assert.Equal(_presets.All.Count, _presets.All.Select(p => p.Id).Distinct().Count());
        Assert.All(_presets.All, preset =>
        {
            Assert.False(string.IsNullOrWhiteSpace(preset.Title));
            Assert.False(string.IsNullOrWhiteSpace(preset.Summary));
            Assert.Contains(preset.Inputs, i => i is { Name: "id", Type: "id" });
            Assert.All(preset.Inputs, i => Assert.Contains(i.Type, new[] { "text", "number", "field", "id", "category", "unit", "previous" }));
        });
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void What_a_preset_makes_as_it_starts_is_an_exercise_the_school_reads(string id)
    {
        var inputs = Starts(_presets.All.Single(p => p.Id == id));
        // The template's own step is called hold already.
        inputs["id"] = "added";
        // A preset that measures from the step before is given that step, as the page gives it.
        if (inputs.ContainsKey("previous")) inputs["previous"] = "hold";
        var made = _presets.Apply(id, inputs);
        Assert.All(made.Checks, check => Assert.Equal("added-check", check!["id"]!.GetValue<string>()));

        // Put into the template's exercise as a constructor does: the step after the others, its checks with the task's.
        var file = Path.Combine(_course, "exercises", "straight-and-level.json");
        var exercise = JsonNode.Parse(File.ReadAllText(file))!;
        var task = exercise["tasks"]![0]!;
        var stepId = made.Step["id"]!.GetValue<string>();
        task["pattern"]!["steps"]!.AsArray().Add(made.Step.DeepClone());
        foreach (var check in made.Checks) task["checks"]!.AsArray().Add(check!.DeepClone());
        task["guide"]!.AsArray().Add(new JsonObject { ["after"] = "hold", ["say"] = made.Step["text"]!.GetValue<string>() });
        File.WriteAllText(file, exercise.ToJsonString());

        var read = CourseReader.Read(_course);
        Assert.True(read.Refused is null, read.Refused?.Problem);
        var step = read.Course!.All.Single().Tasks.Single(t => !t.Opening).Steps.Single(s => s.Id == stepId);
        if (made.Checks.Count == 0)
        {
            // A step nothing can measure is confirmed or timed, and grades nothing.
            Assert.True(step.Manual);
            Assert.Empty(step.Conditions);
            return;
        }

        // What is graded is what is shown: the check looks at this step, and the step measures.
        Assert.True(step.Measure);
        Assert.NotEmpty(step.Conditions);
        Assert.Contains(read.Course.All.Single().Tasks.SelectMany(t => t.Checks), c => c.StepsReferenced.Contains(stepId));
    }

    [Fact]
    public void A_number_may_be_a_variable_and_what_is_left_empty_is_left_out()
    {
        var preset = _presets.All.Single(p => p.Id == "hold-value");
        var inputs = Starts(preset);
        inputs["value"] = "$vy";
        inputs["category"] = "";

        var made = _presets.Apply("hold-value", inputs);

        Assert.Equal("$vy", made.Step["conditions"]![0]!["value"]!.GetValue<string>());
        Assert.Equal("$vy", made.Checks[0]!["target"]!.GetValue<string>());
        Assert.Equal(5, made.Checks[0]!["limit"]!.GetValue<double>());
        Assert.False(made.Checks[0]!.AsObject().ContainsKey("category"));
        // A unit is kept as it is given, with its space: it is written straight after a value.
        Assert.Equal(" kts", made.Checks[0]!["unit"]!.GetValue<string>());
        Assert.Equal(JsonValueKind.True, made.Step["measure"]!.GetValueKind());
    }

    [Theory]
    [InlineData("id", "Not Plain")]
    [InlineData("id", "")]
    [InlineData("value", "seventy")]
    [InlineData("value", "$")]
    [InlineData("value", "NaN")]
    [InlineData("text", "")]
    [InlineData("field", "")]
    public void An_input_that_is_not_what_it_must_be_is_refused_by_its_name(string input, string value)
    {
        var preset = _presets.All.Single(p => p.Id == "hold-value");
        var inputs = Starts(preset);
        inputs[input] = value;

        var refused = Assert.Throws<AuthoringException>(() => _presets.Apply("hold-value", inputs));
        Assert.Equal(400, refused.StatusCode);
        Assert.Contains(preset.Inputs.Single(i => i.Name == input).Label, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_preset_that_measures_from_the_step_before_is_refused_as_a_first_step_and_names_that_step_otherwise()
    {
        var inputs = Starts(_presets.All.Single(p => p.Id == "turn-by"));

        Assert.Contains("step before", Assert.Throws<AuthoringException>(() => _presets.Apply("turn-by", inputs)).Message, StringComparison.Ordinal);

        inputs["previous"] = "ready";
        var made = _presets.Apply("turn-by", inputs);
        Assert.Equal("ready", made.Step["conditions"]![0]!["other"]!.GetValue<string>());
        Assert.Equal("ready", made.Checks[0]!["relativeTo"]!.GetValue<string>());
        Assert.Equal(-90, made.Checks[0]!["target"]!.GetValue<double>());
        Assert.True(made.Checks[0]!["angle"]!.GetValue<bool>());
    }

    [Fact]
    public void An_unknown_preset_is_not_found_and_a_missing_input_is_refused()
    {
        Assert.Equal(404, Assert.Throws<AuthoringException>(() => _presets.Apply("nothing", new Dictionary<string, string>())).StatusCode);
        Assert.Equal(400, Assert.Throws<AuthoringException>(() => _presets.Apply("hold-value", new Dictionary<string, string>())).StatusCode);
    }
}
