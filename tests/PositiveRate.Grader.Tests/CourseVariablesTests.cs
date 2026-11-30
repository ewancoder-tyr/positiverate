using System.Text;
using Xunit;

namespace PositiveRate.Grader.Tests;

public class CourseVariablesTests
{
    private static readonly CourseVariables Variables = new([new CourseVariable("vy", 75, "Vy", "kts"), new CourseVariable("pattern-altitude", 1000, "Pattern altitude", "ft"), new CourseVariable("trim", -0.15, "Trim")]);

    private static string Resolve(string json, CourseVariables? variables = null) =>
        (variables ?? Variables).Resolve(new MemoryStream(Encoding.UTF8.GetBytes(json)), "file.json");

    [Fact]
    public void A_variable_stands_where_a_number_stands()
    {
        Assert.Equal("""{"value":75,"deep":[{"tol":5,"trim":-0.15}]}""", Resolve("""{"value": "$vy", "deep": [{"tol": 5, "trim": "$trim"}]}"""));
    }

    [Fact]
    public void A_variable_is_put_into_a_text_in_figures_or_in_words()
    {
        Assert.Equal("Climb at 75 kts to 1000 ft.", Variables.Text("Climb at {vy} kts to {pattern-altitude} ft."));
        Assert.Equal("Climb at seventy five knots.", Variables.Text("Climb at {vy:words} knots."));
        Assert.Equal("Seventy five knots.", Variables.Text("{vy:Words} knots."));
        Assert.Equal("""{"say":"Level off at one thousand feet."}""", Resolve("""{"say": "Level off at {pattern-altitude:words} feet."}"""));
        // Braces that hold no variable name are the text's own.
        Assert.Equal("Set {A or B}.", Variables.Text("Set {A or B}."));
    }

    [Fact]
    public void A_variable_that_is_not_declared_is_refused_by_name()
    {
        Assert.Contains("file.json: There is no variable named 'vx'", Assert.Throws<InvalidDataException>(() => Resolve("""{"value": "$vx"}""")).Message, StringComparison.Ordinal);
        Assert.Contains("no variable named 'vx'", Assert.Throws<InvalidDataException>(() => Variables.Text("At {vx} kts.")).Message, StringComparison.Ordinal);
        Assert.Contains("form there isn't", Assert.Throws<InvalidDataException>(() => Variables.Text("{vy:shout}")).Message, StringComparison.Ordinal);
        Assert.Contains("can't be written in words", Assert.Throws<InvalidDataException>(() => Variables.Text("{trim:words}")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_course_without_variables_is_read_as_written()
    {
        Assert.Equal("""{"text":"plain","n":1}""", Resolve("""{"text": "plain", "n": 1}""", CourseVariables.None));
    }

    [Fact]
    public void Ids_are_plain_and_declared_once()
    {
        Assert.Contains("lower-case", Assert.Throws<InvalidDataException>(() => new CourseVariables([new CourseVariable("Vy", 75, "Vy")])).Message, StringComparison.Ordinal);
        Assert.Contains("declared twice", Assert.Throws<InvalidDataException>(() => new CourseVariables([new CourseVariable("vy", 75, "Vy"), new CourseVariable("vy", 74, "Vy")])).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, "zero")]
    [InlineData(15, "fifteen")]
    [InlineData(70, "seventy")]
    [InlineData(75, "seventy five")]
    [InlineData(100, "one hundred")]
    [InlineData(105, "one hundred five")]
    [InlineData(155, "one hundred fifty five")]
    [InlineData(1000, "one thousand")]
    [InlineData(2300, "two thousand three hundred")]
    [InlineData(5012, "five thousand twelve")]
    public void Numbers_are_worded_as_the_prompts_write_them(int n, string words) => Assert.Equal(words, NumberWords.Of(n));
}
