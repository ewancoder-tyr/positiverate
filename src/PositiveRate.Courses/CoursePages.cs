namespace PositiveRate.Courses;

// What a course shows beside its lessons: its checklists and its reference page. All of it is the author's content:
// text is shown and never run, and a picture is a file of the course shown as a picture only.

/// <param name="SteamItem">A different name on the steam-gauge panel.</param>
/// <param name="Steam">A different action on the steam-gauge panel.</param>
/// <param name="How">How or why, shown under the line.</param>
/// <param name="Note">A labelled difference from the POH or another source.</param>
public sealed record ChecklistItem(string Item, string Action, string? SteamItem = null, string? Steam = null, string? How = null, string? Note = null);

/// <param name="Why">Why it exists. Shown on screen and left off the printed copy.</param>
public sealed record Checklist(string Title, IReadOnlyList<ChecklistItem> Items, string? When = null, string? Why = null);

public sealed record ChecklistSection(string Title, IReadOnlyList<Checklist> Lists);

/// <summary>A whole set of checklists for one way of using them: a short one for flight, a full one for learning.</summary>
/// <param name="Id">Keeps the student's marks on this set apart from those on other sets.</param>
/// <param name="Label">What the choice between sets calls it, such as "Quick".</param>
/// <param name="Source">Where the lists come from, shown under them.</param>
/// <param name="Detailed">Every line shows its how and why.</param>
/// <param name="Rules">Rules for using the lists, shown above them.</param>
public sealed record ChecklistSet(string Id, string Label, string Summary, IReadOnlyList<ChecklistSection> Sections, string? Source = null, bool Detailed = false, IReadOnlyList<string>? Rules = null);

public sealed record CourseChecklists(string Title, string Lede, IReadOnlyList<ChecklistSet> Sets);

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
