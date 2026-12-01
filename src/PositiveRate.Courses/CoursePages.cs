namespace PositiveRate.Courses;

// What a course shows beside its lessons: its checklists and its reference page. All of it is the author's content:
// text is shown and never run, and a picture is a file of the course shown as a picture only.

/// <summary>One fit of the aircraft whose checklist lines differ: a panel, an engine, floats.</summary>
public sealed record ChecklistVariant(string Id, string Label);

/// <summary>What a line reads on one variant, where that differs.</summary>
public sealed record ChecklistItemVariant(string? Item = null, string? Action = null);

/// <param name="Detail">How or why, shown under the line.</param>
/// <param name="Note">A labelled difference from the POH or another source.</param>
/// <param name="Variants">By variant id: what the line reads there, or null where that variant has no such line.</param>
public sealed record ChecklistItem(string Item, string Action, string? Detail = null, string? Note = null, IReadOnlyDictionary<string, ChecklistItemVariant?>? Variants = null);

/// <summary>What is run in one go.</summary>
/// <param name="Id">Keeps the student's marks on the list when its title changes.</param>
/// <param name="When">The condition for running the list.</param>
/// <param name="Why">Why it exists. Shown on screen and left off the printed copy.</param>
public sealed record ChecklistList(string Id, string Title, IReadOnlyList<ChecklistItem> Items, string? When = null, string? Why = null);

/// <summary>A phase of the flight.</summary>
public sealed record ChecklistGroup(string Id, string Title, IReadOnlyList<ChecklistList> Lists);

/// <summary>
/// One checklist of the aircraft: a short one for flight, a full one for learning. The shape is the checklists app's own
/// (<c>checklists/docs/format.md</c>), so a checklist exported there is put into a course as it is.
/// </summary>
/// <param name="Id">Keeps the student's marks on this checklist apart from those on the others.</param>
/// <param name="Source">Where the lists come from, shown under them.</param>
/// <param name="Rules">Rules for using the lists, shown above them.</param>
public sealed record Checklist(string Id, string Title, string Summary, IReadOnlyList<ChecklistGroup> Groups, string? Source = null, IReadOnlyList<string>? Rules = null);

/// <param name="Variants">The fits the student chooses between. The first is shown until they choose.</param>
public sealed record CourseChecklists(string Title, string Lede, IReadOnlyList<Checklist> Checklists, IReadOnlyList<ChecklistVariant>? Variants = null)
{
    /// <summary>What a course's checklists must not be: an id that cannot key a mark or is there twice, a variant the course does not name.</summary>
    public IEnumerable<string> Problems()
    {
        var variants = (Variants ?? []).Select(v => v.Id).ToList();
        foreach (var id in variants.Where(id => !IsId(id))) yield return $"The variant '{id}' needs an id of {IdRule}.";
        foreach (var id in Twice(variants)) yield return $"The variant '{id}' is there twice.";
        foreach (var id in Checklists.Select(c => c.Id).Where(id => !IsId(id))) yield return $"The checklist '{id}' needs an id of {IdRule}.";
        foreach (var id in Twice(Checklists.Select(c => c.Id))) yield return $"The checklist '{id}' is there twice.";

        foreach (var checklist in Checklists)
        {
            var lists = checklist.Groups.SelectMany(g => g.Lists).ToList();
            foreach (var id in checklist.Groups.Select(g => g.Id).Concat(lists.Select(l => l.Id)).Where(id => !IsId(id))) yield return $"In the checklist '{checklist.Id}', '{id}' needs an id of {IdRule}.";
            foreach (var id in Twice(checklist.Groups.Select(g => g.Id))) yield return $"In the checklist '{checklist.Id}', the group '{id}' is there twice.";
            foreach (var id in Twice(lists.Select(l => l.Id))) yield return $"In the checklist '{checklist.Id}', the list '{id}' is there twice.";
            foreach (var list in lists)
                foreach (var variant in list.Items.SelectMany(i => i.Variants?.Keys ?? []).Distinct().Where(v => !variants.Contains(v)))
                    yield return $"The list '{list.Id}' of the checklist '{checklist.Id}' has a line for the variant '{variant}', which the course's checklists don't name.";
        }
    }

    private const string IdRule = "lower-case letters, digits, and single dashes";

    private static bool IsId(string id) => id.Split('-').All(part => part.Length > 0 && part.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9'));

    private static IEnumerable<string> Twice(IEnumerable<string> ids) => ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key);
}

/// <summary>A labelled point on a picture. Coordinates are in the picture's own units.</summary>
public sealed record ImagePoint(double X, double Y, double LabelX, double LabelY, string Title, IReadOnlyList<string>? Lines = null);

/// <summary>A band on the airspeed indicator, in knots.</summary>
/// <param name="Tone">white, green, or yellow.</param>
public sealed record SpeedArc(string Label, double From, double To, string Tone);

public sealed record SpeedMark(string Label, double Knots);

/// <summary>The airspeed indicator laid out flat.</summary>
public sealed record SpeedTape(double Min, double Max, IReadOnlyList<SpeedArc> Arcs, double NeverExceed, IReadOnlyList<SpeedMark> Marks);

/// <summary>One figure of the aircraft that a lesson can point to: "Vy / climb", "75 kts".</summary>
public sealed record Figure(string Id, string Label, string Value, string? Note = null, string? Source = null);

/// <summary>
/// One block of a page. Its type says which of the fields it uses:
/// "text" (Text, Items), "table" (Columns, Rows, Note), "image" (Src, Alt, Caption), "annotated-image" (Src, Alt, Width, Height, Points),
/// "speed-tape" (Tape), "figures" (Figures). Any block may have a Title, and an Id for a lesson to show it by.
/// </summary>
public sealed record PageBlock(
    string Type, string? Id = null, string? Title = null, string? Text = null, IReadOnlyList<string>? Items = null, string? Note = null,
    IReadOnlyList<string>? Columns = null, IReadOnlyList<IReadOnlyList<string>>? Rows = null,
    string? Src = null, string? Alt = null, string? Caption = null, double? Width = null, double? Height = null, IReadOnlyList<ImagePoint>? Points = null,
    SpeedTape? Tape = null, IReadOnlyList<Figure>? Figures = null)
{
    private static readonly string[] Tones = ["white", "green", "yellow"];

    public IEnumerable<string> Problems()
    {
        switch (Type)
        {
            case "text":
                if (Text is null && Items is not { Count: > 0 }) yield return "A text block needs a text or items.";
                break;
            case "table":
                if (Columns is not { Count: > 0 } || Rows is null) yield return "A table block needs columns and rows.";
                else if (Rows.Any(row => row.Count != Columns.Count)) yield return $"A row of the table '{Title}' doesn't have one cell per column.";
                break;
            case "image":
            case "annotated-image":
                if (Src is null || Alt is null) yield return $"A picture needs its file (src) and a description of it (alt).";
                else if (!CourseFiles.IsPicture(Src)) yield return $"The picture '{Src}' must be a file in the course's images folder: png, jpg, webp, or svg.";
                if (Type == "annotated-image" && (Width is not > 0 || Height is not > 0 || Points is not { Count: > 0 })) yield return "An annotated image needs its width, its height, and points.";
                break;
            case "speed-tape":
                if (Tape is null) yield return "A speed-tape block needs its tape.";
                else if (Tape.Max <= Tape.Min) yield return "A speed tape must end above where it begins.";
                else if (Tape.Arcs.FirstOrDefault(a => !Tones.Contains(a.Tone)) is { } arc) yield return $"The arc '{arc.Label}' must be white, green, or yellow.";
                break;
            case "figures":
                if (Figures is not { Count: > 0 }) yield return "A figures block needs figures.";
                break;
            default:
                yield return $"There is no kind of block named '{Type}'.";
                break;
        }
    }
}

public sealed record CoursePage(string Title, IReadOnlyList<PageBlock> Blocks, string? Lede = null);

public sealed record CourseLink(string Label, string Url);

// Theory topics. A lesson and a section name the topics read with them.

public sealed record TheoryPoint(string Text, IReadOnlyList<string>? Sub = null);

/// <param name="Color">amber, sky, or white: the color of the thing in the picture that the label names.</param>
public sealed record FigureKey(string Color, string Label);

/// <param name="Key">What the picture's colors stand for.</param>
public sealed record TheoryFigure(string Src, string Alt, string Caption, IReadOnlyList<FigureKey>? Key = null);

/// <summary>A titled block of supplementary material.</summary>
public sealed record TheorySection(string Title, IReadOnlyList<TheoryPoint> Points);

/// <param name="Additional">A standalone background topic, listed after the core topics of the course.</param>
/// <param name="Sections">Additional background, shown after the main points.</param>
public sealed record TheoryTopic(
    string Id, string Title, string Tagline, IReadOnlyList<TheoryPoint> Points, bool Additional = false,
    TheoryFigure? Figure = null, IReadOnlyList<TheorySection>? Sections = null, IReadOnlyList<CourseLink>? Links = null);
