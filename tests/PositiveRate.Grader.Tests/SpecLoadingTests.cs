using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>A malformed exercise must be refused when it is loaded, with a message that says what is wrong, never discovered in flight.</summary>
public class SpecLoadingTests
{
    private const string Valid = """
        {
          "exerciseId": "test", "syllabusVersion": 1, "aircraft": "C172", "focus": [{ "field": "bankDeg", "label": "Bank", "unit": "°" }],
          "tasks": [{
            "id": "turn", "title": "Turn", "how": [], "notice": [{ "id": "n", "text": "Held the bank.", "check": "bank" }],
            "guide": [{ "after": "start", "say": "Bank." }, { "after": "in", "say": "Hold it." }],
            "checks": [{ "id": "bank", "type": "maxAbs", "label": "Bank", "field": "bankDeg", "limit": 35, "unit": "°", "step": "in" }],
            "pattern": { "kind": "sequence", "steps": [
              { "id": "in", "text": "Bank", "conditions": [{ "field": "bankDeg", "op": ">=", "value": 20 }], "holdSeconds": 3, "measure": true }
            ] }
          }]
        }
        """;

    private static string Refusal(string json) => Assert.Throws<InvalidDataException>(() => SyllabusJson.Read(json, "test")).Message;

    [Fact]
    public void A_duration_check_on_a_stretch_with_nothing_in_it_is_not_measured()
    {
        // The step is done but not measured, so its stretch is empty: the check has nothing to time, and must not fall over.
        var json = Valid.Replace("\"holdSeconds\": 3, \"measure\": true", "\"holdSeconds\": 3", StringComparison.Ordinal)
            .Replace("\"checks\": [", "\"checks\": [{ \"id\": \"long\", \"type\": \"duration\", \"label\": \"Long\", \"limit\": 5, \"step\": \"in\" }, ", StringComparison.Ordinal);
        var samples = Enumerable.Range(0, 60).Select(i => new PositiveRate.Protocol.TelemetrySample { SimTimeS = i * 0.1, WallTimeMs = 0, PitchDeg = 0, BankDeg = 25 }).ToList();

        var check = ExerciseGrader.Grade(samples, SyllabusJson.Read(json, "test"), Strictness.Standard).Tasks[0].Checks.Single(c => c.Id == "long");

        Assert.Equal(CheckStatus.NotChecked, check.Status);
        Assert.Equal("Not measured", check.Actual);
    }

    [Fact]
    public void A_well_formed_exercise_loads() => Assert.Equal("test", SyllabusJson.Read(Valid, "test").ExerciseId);

    [Theory]
    [InlineData("\"type\": \"maxAbs\"", "\"type\": \"maxAbsolute\"", "maxAbsolute")]
    [InlineData("\"op\": \">=\"", "\"op\": \"=>\"", "=>")]
    [InlineData("\"kind\": \"sequence\"", "\"kind\": \"series\"", "series")]
    [InlineData("\"field\": \"bankDeg\", \"op\"", "\"field\": \"bankDegrees\", \"op\"", "bankDegrees")]
    [InlineData("\"limit\": 35", "\"limt\": 35", "limt")]
    [InlineData("\"holdSeconds\": 3, ", "", "holdSeconds")]
    [InlineData("\"step\": \"in\"", "\"step\": \"out\"", "unknown step 'out'")]
    [InlineData("\"check\": \"bank\"", "\"check\": \"speed\"", "unknown check 'speed'")]
    [InlineData("\"after\": \"in\"", "\"after\": \"rolled\"", "unknown milestone 'rolled'")]
    [InlineData("\"id\": \"in\", \"text\"", "\"id\": \"start\", \"text\"", "reserved")]
    public void A_mistake_is_refused_with_a_message_that_names_it(string from, string to, string named)
    {
        Assert.Contains(from, Valid, StringComparison.Ordinal);

        Assert.Contains(named, Refusal(Valid.Replace(from, to, StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_kind_of_check_condition_and_pattern_is_named_and_described()
    {
        var kinds = SpecTypes.Checks.Concat(SpecTypes.Conditions).Concat(SpecTypes.Patterns).ToList();

        Assert.Contains(SpecTypes.Checks, k => k.Name == "deviation");
        Assert.Contains(SpecTypes.Conditions, k => k.Name == "steady");
        Assert.Contains(SpecTypes.Patterns, k => k.Name == "sequence");
        Assert.All(kinds, k => Assert.False(string.IsNullOrWhiteSpace(k.Summary)));
    }
}
