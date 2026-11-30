using System.Text.Json;
using System.Text.Json.Serialization;

namespace PositiveRate.Courses;

/// <summary>One published version of a course, as the catalog lists it.</summary>
/// <param name="Id">From the course's manifest, as are the version, format, title, summary, author, aircraft, aircraft name, and licence.</param>
/// <param name="Format">The course format the package is written in. A school takes only a format up to its own (<see cref="CourseFormat.Current"/>).</param>
/// <param name="Stages">Counted when the course was published.</param>
/// <param name="Lessons">Without the practice lessons.</param>
/// <param name="Official">The catalog says so, never the package.</param>
/// <param name="Url">Relative to the index, so the catalog can be served from any address (<see cref="Address"/>).</param>
/// <param name="Size">The archive's size in bytes.</param>
/// <param name="Sha256">Of the archive, in hex. A school checks it before it unpacks anything.</param>
/// <param name="Order">From the manifest (<see cref="CourseOrder"/>). Null when it states none.</param>
/// <param name="Unfinished">From the manifest (<see cref="CourseManifest.Unfinished"/>). Written only when true.</param>
/// <param name="Voices">The voices downloaded apart from the course, each its own archive (<see cref="VoiceArchive"/>). Null when there are none.</param>
/// <param name="DefaultVoice">From the manifest. Null when the course comes with no voice.</param>
public sealed record CatalogEntry(
    string Id, int Version, int Format, string Title, string Summary, string Author, string Aircraft,
    int Stages, int Lessons, bool Official, string Url, long Size, string Sha256, DateTimeOffset PublishedAt,
    string? AircraftName = null, string? Licence = null, int? Order = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Unfinished = false,
    IReadOnlyList<CatalogVoice>? Voices = null, string? DefaultVoice = null)
{
    /// <param name="index">The address the index was read from.</param>
    public Uri Address(Uri index) => new(index, Url);

    /// <summary>Null when the entry can be offered.</summary>
    internal string? Problem()
    {
        if (!CourseIds.IsPlain(Id)) return $"the id '{Id}' is not a course id";
        if (Version < 1 || Format < 1) return $"the version and the format of '{Id}' are whole numbers from 1";
        if (string.IsNullOrWhiteSpace(Url)) return $"'{Id}' has no address";
        if (!CourseOrder.IsPlace(Order)) return $"the order of '{Id}' is not a whole number from 1 to {CourseOrder.Highest}";
        if (Size < 0) return $"'{Id}' has a size below zero";
        if (Sha256.Length != 64 || !Sha256.All(char.IsAsciiHexDigit)) return $"the checksum of '{Id}' is not a SHA-256 in hex";
        if (Voices is not null && (Voices.Any(voice => voice is null) || Voices.FirstOrDefault(voice => !voice.IsSound) is not null)) return $"a voice of '{Id}' has no name, address, or checksum that can be used";
        return null;
    }
}

/// <summary>One voice of a published course that is downloaded apart from it.</summary>
/// <param name="Id">The name of the voice's folder in the course.</param>
/// <param name="Url">Relative to the index.</param>
/// <param name="Size">The archive's size in bytes.</param>
/// <param name="Sha256">Of the archive, in hex. A school checks it before it unpacks anything.</param>
public sealed record CatalogVoice(string Id, string Label, string Url, long Size, string Sha256, int Lines)
{
    /// <param name="index">The address the index was read from.</param>
    public Uri Address(Uri index) => new(index, Url);

    internal bool IsSound => CourseVoices.IsId(Id) && !string.IsNullOrWhiteSpace(Url) && Size >= 0 && Sha256 is { Length: 64 } && Sha256.All(char.IsAsciiHexDigit);
}

/// <summary>
/// The catalog's list of published courses, the file <see cref="FileName"/> beside the archives. It is a static file, so it cannot
/// answer a school with only what that school reads: it lists every published version of every course, and the school chooses
/// (<see cref="Offer"/>). The publisher writes it and a school reads it, with these same types.
/// </summary>
/// <param name="Format">The format of the index itself (<see cref="Current"/>), not the course format.</param>
public sealed record CatalogIndex(int Format, IReadOnlyList<CatalogEntry> Courses)
{
    /// <summary>The index format this code writes, and the latest it reads. Raised only when an earlier school could no longer read the index.</summary>
    public const int Current = 1;

    /// <summary>In the catalog's folder, and at the end of the catalog's address.</summary>
    public const string FileName = "index.json";

    /// <summary>Indented for people to read. An unknown property is skipped, so the index can say more without a new format.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static CatalogIndex Empty { get; } = new(Current, []);

    /// <summary>
    /// Without the courses whose latest version is unfinished (<see cref="CatalogEntry.Unfinished"/>): a school neither lists nor
    /// downloads them. They stay in the index for the catalog's own tools.
    /// </summary>
    public CatalogIndex Finished() => this with { Courses = [.. Courses.Where(c => Latest(c.Id)?.Unfinished != true)] };

    /// <summary>Whatever its format. Null when the course was never published.</summary>
    public CatalogEntry? Latest(string id) => Courses.Where(c => c.Id == id).MaxBy(c => c.Version);

    /// <summary>
    /// Of each course, the newest version written in a course format the school reads, in listing order (<see cref="InOrder"/>).
    /// A course whose every version is too new is left out (<see cref="Latest"/> still finds it, to say "needs a newer school").
    /// </summary>
    /// <param name="courseFormat">The latest course format the asking school reads.</param>
    public IReadOnlyList<CatalogEntry> Offer(int courseFormat) =>
        [.. InOrder(Courses.Where(c => c.Format <= courseFormat).GroupBy(c => c.Id).Select(versions => versions.MaxBy(c => c.Version)!))];

    /// <summary>Official courses first, then in the one order of courses (<see cref="CourseOrder"/>).</summary>
    public static IEnumerable<CatalogEntry> InOrder(IEnumerable<CatalogEntry> entries) =>
        entries.GroupBy(c => c.Official).OrderByDescending(group => group.Key)
            .SelectMany(group => group.Listed(c => c.Author, c => c.Order, c => c.Title, c => c.Id));

    /// <summary>The index may come from another machine, so nothing in it is believed beyond its shape.</summary>
    /// <exception cref="InvalidDataException">The index is damaged, written in a later format, or lists something that cannot be a published course.</exception>
    public static CatalogIndex Read(Stream json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("format", out var format) && format.TryGetInt32(out var written) && written > Current)
                throw new InvalidDataException($"The catalog is written in index format {written}, and this school reads up to format {Current}. Update the school to read it.");

            var index = root.Deserialize<CatalogIndex>(Json) ?? throw new InvalidDataException("The catalog's index is empty.");
            if (index.Format < 1) throw new InvalidDataException("The catalog's index has no format number.");
            if (index.Courses.Any(c => c is null)) throw new InvalidDataException("The catalog's index can't be used: it lists nothing where a course should be.");
            if (index.Courses.Select(c => c.Problem()).FirstOrDefault(problem => problem is not null) is { } wrong) throw new InvalidDataException($"The catalog's index can't be used: {wrong}.");
            if (index.Courses.GroupBy(c => (c.Id, c.Version)).FirstOrDefault(g => g.Count() > 1) is { } twice)
                throw new InvalidDataException($"The catalog's index can't be used: version {twice.Key.Version} of '{twice.Key.Id}' is listed twice.");
            return index;
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"The catalog's index can't be read: {e.Message}", e);
        }
    }

    /// <summary>Sorted by id and version, so the file changes only where the catalog did.</summary>
    public void Write(Stream to) =>
        JsonSerializer.Serialize(to, this with { Courses = [.. Courses.OrderBy(c => c.Id, StringComparer.Ordinal).ThenBy(c => c.Version)] }, Json);
}
