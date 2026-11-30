using System.Text;
using Xunit;

namespace PositiveRate.Courses.Tests;

/// <summary>The catalog's index: what a publisher writes, a school reads, and what a school is offered of it.</summary>
public sealed class CatalogIndexTests
{
    private static CatalogEntry Entry(string id, int version, int format = 1, bool official = false, string? title = null) =>
        new(id, version, format, title ?? id, "Summary", "Author", "C172", 3, 20, official, $"{id}-{version}.zip", 1234, new string('a', 64), new DateTimeOffset(2026, 11, 22, 10, 0, 0, TimeSpan.Zero), "Cessna 172", "MIT");

    private static CatalogIndex Read(string json) => CatalogIndex.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    private static string Written(CatalogIndex index)
    {
        using var stream = new MemoryStream();
        index.Write(stream);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public void What_is_written_is_read_back_the_same_in_the_order_of_ids_and_versions()
    {
        var index = new CatalogIndex(CatalogIndex.Current, [Entry("sky", 2), Entry("sea", 1) with { Licence = null, AircraftName = null }, Entry("sky", 1)]);

        var read = Read(Written(index));

        Assert.Equal(CatalogIndex.Current, read.Format);
        Assert.Equal([index.Courses[1], index.Courses[2], index.Courses[0]], read.Courses);
    }

    [Fact]
    public void The_file_names_its_properties_as_the_schools_api_does()
    {
        var json = Written(new CatalogIndex(CatalogIndex.Current, [Entry("sky", 1, official: true)]));

        foreach (var name in new[] { "format", "courses", "id", "version", "title", "summary", "author", "aircraft", "aircraftName", "licence", "stages", "lessons", "official", "url", "size", "sha256", "publishedAt" })
            Assert.Contains($"\"{name}\":", json, StringComparison.Ordinal);
        Assert.Contains("\"publishedAt\": \"2026-11-22T10:00:00+00:00\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void A_school_is_offered_the_newest_version_it_can_read_ours_first()
    {
        var index = new CatalogIndex(1, [
            Entry("sky", 1), Entry("sky", 2), Entry("sky", 3, format: 2),
            Entry("future", 1, format: 2),
            Entry("ours", 5, official: true, title: "Zulu"), Entry("alpha", 1, title: "alpha")]);

        Assert.Equal([("ours", 5), ("alpha", 1), ("sky", 2)], index.Offer(1).Select(c => (c.Id, c.Version)));
        Assert.Equal([("ours", 5), ("alpha", 1), ("future", 1), ("sky", 3)], index.Offer(2).Select(c => (c.Id, c.Version)));
        Assert.Equal(3, index.Latest("sky")!.Version);
        Assert.Equal(2, index.Latest("future")!.Format);
        Assert.Null(index.Latest("nothing"));
    }

    /// <summary>
    /// A course states its place among its author's courses: lowest first, then those that state none by title. It is one author's order,
    /// so another author's course is not put behind or ahead by it, and ours still come first.
    /// </summary>
    [Fact]
    public void An_authors_courses_are_offered_in_the_order_they_state_then_by_title()
    {
        CatalogEntry By(string author, string id, string title, int? order = null, bool official = false) => Entry(id, 1, official: official, title: title) with { Author = author, Order = order };
        var index = new CatalogIndex(1, [
            By("Us", "advanced", "C172 PPL: Advanced", 30, official: true), By("Us", "extreme", "C172 PPL: Extreme conditions", 20, official: true),
            By("Us", "solo", "C172 PPL: First Solo", 10, official: true), By("Us", "unplaced", "A course", official: true),
            By("Zed", "zed-b", "Beta", 2), By("Zed", "zed-a", "Alpha"), By("Amy", "amy", "Zebra", 9000)]);

        Assert.Equal(["solo", "extreme", "advanced", "unplaced", "amy", "zed-b", "zed-a"], index.Offer(1).Select(c => c.Id));
        Assert.Equal(30, Read(Written(index)).Latest("advanced")!.Order);
        Assert.Null(Read(Written(index)).Latest("zed-a")!.Order);
        Assert.DoesNotContain("\"order\": null", Written(index), StringComparison.Ordinal);
    }

    /// <summary>An index says that a course is unfinished only where it is, so an index of finished courses reads as it always did.</summary>
    [Fact]
    public void An_unfinished_course_is_listed_as_unfinished_and_the_others_say_nothing()
    {
        var index = new CatalogIndex(1, [Entry("rough", 1) with { Unfinished = true }, Entry("sky", 1)]);

        var read = Read(Written(index));

        Assert.True(read.Latest("rough")!.Unfinished);
        Assert.False(read.Latest("sky")!.Unfinished);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(Written(index), "\"unfinished\""));
    }

    [Fact]
    public void Finished_leaves_out_every_version_of_a_course_whose_latest_is_unfinished()
    {
        var index = new CatalogIndex(1, [Entry("rough", 1), Entry("rough", 2) with { Unfinished = true }, Entry("sky", 1) with { Unfinished = true }, Entry("sky", 2), Entry("plain", 1)]);

        Assert.Equal(["plain", "sky", "sky"], index.Finished().Courses.Select(c => c.Id).Order());
        Assert.Equal(5, index.Courses.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10000)]
    public void An_index_with_an_order_that_is_no_place_is_not_used(int order)
    {
        var index = new CatalogIndex(1, [Entry("sky", 1) with { Order = order }]);

        Assert.Contains("order", Assert.Throws<InvalidDataException>(() => Read(Written(index))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_archives_address_is_relative_to_the_index()
    {
        var entry = Entry("sky", 2);

        Assert.Equal("https://example.org/catalog/sky-2.zip", entry.Address(new Uri("https://example.org/catalog/index.json")).ToString());
    }

    [Fact]
    public void A_property_this_code_has_never_heard_of_is_passed_over()
    {
        var json = Written(new CatalogIndex(1, [Entry("sky", 1)])).Replace("\"id\": \"sky\",", "\"id\": \"sky\", \"downloads\": 12,", StringComparison.Ordinal);

        Assert.Equal("sky", Assert.Single(Read(json).Courses).Id);
    }

    [Fact]
    public void An_index_of_a_later_format_says_to_update_the_school()
    {
        var failed = Assert.Throws<InvalidDataException>(() => Read("{ \"format\": 2, \"somethingNew\": {} }"));

        Assert.Contains("Update the school", failed.Message, StringComparison.Ordinal);
    }

    public static TheoryData<string, string> Wrong => new()
    {
        { "not json", "can't be read" },
        { "null", "empty" },
        { "{ \"courses\": [] }", "can't be read" },
        { "{ \"format\": 0, \"courses\": [] }", "no format number" },
        { "{ \"format\": 1, \"courses\": [null] }", "nothing where a course should be" },
        { "{ \"format\": 1, \"courses\": null }", "can't be read" },
        { "{ \"format\": 1, \"courses\": [{ \"id\": \"sky\" }] }", "can't be read" },
    };

    [Theory]
    [MemberData(nameof(Wrong))]
    public void A_damaged_index_is_refused(string json, string problem)
    {
        Assert.Contains(problem, Assert.Throws<InvalidDataException>(() => Read(json)).Message, StringComparison.Ordinal);
    }

    public static TheoryData<string, string, string> WrongEntries => new()
    {
        { "\"id\": \"sky\"", "\"id\": \"../sky\"", "not a course id" },
        { "\"version\": 1", "\"version\": 0", "whole numbers from 1" },
        { "\"url\": \"sky-1.zip\"", "\"url\": \"\"", "no address" },
        { "\"size\": 1234", "\"size\": -1", "below zero" },
        { "aaaa\"", "aaa\"", "not a SHA-256" },
    };

    [Theory]
    [MemberData(nameof(WrongEntries))]
    public void An_entry_that_cannot_be_a_published_course_refuses_the_index(string from, string to, string problem)
    {
        var json = Written(new CatalogIndex(1, [Entry("sky", 1)])).Replace(from, to, StringComparison.Ordinal);

        Assert.Contains(problem, Assert.Throws<InvalidDataException>(() => Read(json)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_version_listed_twice_refuses_the_index()
    {
        var one = Written(new CatalogIndex(1, [Entry("sky", 1)]));
        var entry = one[one.IndexOf("    {", StringComparison.Ordinal)..one.LastIndexOf("    }", StringComparison.Ordinal)] + "    }";

        var failed = Assert.Throws<InvalidDataException>(() => Read($"{{ \"format\": 1, \"courses\": [{entry}, {entry}] }}"));

        Assert.Contains("listed twice", failed.Message, StringComparison.Ordinal);
    }
}
