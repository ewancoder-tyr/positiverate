using System.Text.Json;
using System.Text.Json.Serialization;

namespace PositiveRate.Courses;

/// <summary>
/// What a course package says about itself, in its manifest.json. The id names the course everywhere: in its folder, in addresses, and on everything a student does in it.
/// </summary>
/// <param name="Format">The course format the package is written in (<see cref="CourseFormat"/>). A school refuses a course of a later format than it reads.</param>
/// <param name="Version">Raised by the author with each published change to the course, from 1.</param>
/// <param name="Aircraft">The ICAO type the course is written for, such as C172.</param>
/// <param name="LowFuelKg">The fuel on board, in kilograms, at which the aircraft is down to its reserve and the instructor says so. Null for no warning.</param>
/// <param name="AircraftName">The aircraft as a page names it, such as "Cessna 172". Null to show the ICAO type.</param>
/// <param name="Order">The course's place among its author's courses, lowest first (<see cref="CourseOrder"/>). Null to come after those that state one, by title.</param>
/// <param name="Unfinished">
/// The author's word that the course is not finished: not reviewed, not tested, likely to be wrong in places. A school marks such a course
/// wherever it names it and teaches it like any other. One flag, not a scale.
/// </param>
/// <param name="ClonedFrom">The course this one was started from as a copy (<see cref="CourseOrigin"/>). It changes nothing in how the course is taught.</param>
/// <param name="DefaultVoice">
/// The voice the course comes with, heard until the student chooses another: the name of its folder under the course's voice folder.
/// A published course brings this voice whole and one sample line of every other voice (<see cref="VoiceSamples"/>).
/// Null when the course comes with no recorded voice: the synthetic one speaks until one is downloaded.
/// </param>
public sealed record CourseManifest(string Id, int Format, int Version, string Title, string Summary, string Author, string Aircraft, string? Licence = null, string? AircraftName = null, double? LowFuelKg = null, int? Order = null, bool Unfinished = false, CourseOrigin? ClonedFrom = null, string? DefaultVoice = null)
{
    [JsonIgnore]
    public bool HasPlainId => CourseIds.IsPlain(Id);
}

/// <param name="Version">Its version when the copy was made.</param>
public sealed record CourseOrigin(string Id, int Version);

/// <summary>
/// The version of the course format: everything a course package can hold and how it is written. Raised whenever a course can say something
/// that an earlier school could not read (a new file, property, kind of check, kind of block), so a school can tell a course that is too new
/// for it from one that is wrong, and a catalog can offer each school only what it reads.
/// </summary>
public static class CourseFormat
{
    /// <summary>
    /// The latest format this school reads. It reads every format up to it.
    /// Format 2: two voice folders, <c>voice/</c> and <c>voice-fallback/</c> (<see cref="LineAudio"/>).
    /// Format 3: the manifest's <c>order</c> (<see cref="CourseOrder"/>).
    /// Format 4: a part's own <c>setUp</c> and <c>weather</c>, wind relative to the runway in use (<c>windFromRunwayDeg</c>), telemetry fields for the runway's direction and the crosswind.
    /// Format 5: the manifest's <c>unfinished</c> (<see cref="CourseManifest.Unfinished"/>), and a part's <c>caution</c>.
    /// Format 6: <c>aimPointM</c> on a set-up on final or base, meters past the threshold.
    /// Format 7: the manifest's <c>clonedFrom</c> (<see cref="CourseOrigin"/>).
    /// Format 8: <c>voice/</c> is a folder of voices, one folder each (<see cref="CourseVoices"/>); audio directly in <c>voice/</c> is not played.
    /// Format 9: a line's audio may be Opus in an Ogg file (<c>.opus</c>) instead of an mp3 (<see cref="LineAudio.Find"/>).
    /// Format 10: the manifest's <c>defaultVoice</c>, and one sample line of each voice in <c>voice-samples/</c> (<see cref="VoiceSamples"/>).
    /// Format 11: <c>percent</c> on a <c>range</c> check, and <c>angle</c> on an <c>atStep</c> check (a heading's change the short way round).
    /// Format 12: <c>where</c> on a check (only the moments where conditions hold), and <c>first</c> (only the first of them).
    /// Format 13: <c>unaided</c> on an exercise (flown without help unless the student turns it on).
    /// Format 14: <c>relaxed</c> on a check (wider limits a miss still passes within, as a note).
    /// Format 15: <c>startPlace</c> on an exercise (a spot the student may choose to begin at, cold and dark, in a new flight of the sim).
    /// Format 16: <c>alternativeOf</c> and <c>variant</c> on an exercise (another way to fly a lesson, chosen by the student; a pass of any passes it).
    /// Format 17: <c>checklists.json</c> holds checklists in the checklists app's format: groups of lists with ids, a line's <c>detail</c>, and the
    /// aircraft's <c>variants</c> in place of a second wording for steam gauges. The earlier <c>sets</c> are no longer read.
    /// Format 18: <c>cloud</c> in an exercise's <c>weather</c> (the aircraft inside a solid layer of cloud, for flight by the instruments).
    /// </summary>
    public const int Current = 18;

    // The first format that has each of these. A package that uses one is offered only to schools that read it (see Needed).
    public const int VoiceSamples = 10;

    public const int OpusAudio = 9;

    public const int Voices = 8;

    public const int FallbackVoice = 2;

    public const int Order = 3;

    public const int Unfinished = 5;

    public const int ClonedFrom = 7;

    /// <summary>
    /// The earliest format a school must read to take a package with this manifest, whatever format the manifest states: an
    /// earlier school would refuse a property it does not know.
    /// </summary>
    public static int Needed(CourseManifest manifest) =>
        new[] { manifest.Format, manifest.Order is null ? 1 : Order, manifest.Unfinished ? Unfinished : 1, manifest.ClonedFrom is null ? 1 : ClonedFrom, manifest.DefaultVoice is null ? 1 : VoiceSamples }.Max();

    /// <summary>Refuses a later format by saying so, before the strict read would refuse it for a property this school does not know.</summary>
    /// <exception cref="InvalidDataException">The course is written in a later format than this school reads.</exception>
    public static void Require(Stream manifest, string name)
    {
        using var document = JsonDocument.Parse(manifest);
        if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("format", out var format) && format.TryGetInt32(out var written) && written > Current)
            throw new InvalidDataException($"{name}: the course is written in course format {written}, and this school reads up to format {Current}. Update the school to take it.");
    }
}
