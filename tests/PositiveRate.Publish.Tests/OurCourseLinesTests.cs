using PositiveRate.Server;
using Xunit;

namespace PositiveRate.Publish.Tests;

/// <summary>
/// Our own courses, published with the school's real lines: each brings audio of its own prompts, and stays within the catalog's limit.
/// </summary>
public sealed class OurCourseLinesTests
{
    /// <summary>C172 PPL: First Solo.</summary>
    public const string Id = "positive-rate-ppl";

    /// <summary>C172 PPL: Extreme conditions.</summary>
    public const string ExtremeId = "positive-rate-ppl-extreme";

    /// <summary>C172 PPL: Visual navigation.</summary>
    public const string NavigationId = "positive-rate-ppl-navigation";

    /// <summary>C172 IFR: Instrument flying.</summary>
    public const string InstrumentId = "positive-rate-ifr";

    /// <summary>C172 PPL: Advanced, unfinished and kept in <c>drafts/</c>.</summary>
    public const string AdvancedId = "positive-rate-ppl-advanced";

    public static string CheckoutRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "PositiveRate.slnx"))) dir = dir.Parent;
        return dir.FullName;
    }

    [Theory]
    [InlineData(Id, 400)]
    [InlineData(NavigationId, 80)]
    [InlineData(InstrumentId, 30)]
    [InlineData(ExtremeId, 25)]
    [InlineData(AdvancedId, 140)]
    public void The_lines_a_course_brings_are_its_own_prompts_within_what_the_catalog_speaks(string id, int atLeast)
    {
        var course = CourseReader.Read(Path.Combine(CheckoutRoot(), id == AdvancedId ? "drafts" : "courses", id)).Course!;

        Assert.InRange(course.Prompts.Count, atLeast + 1, PublishLimits.MaxLines);
    }
}
