using System.Text.Json;
using System.Text.Json.Serialization;
using PositiveRate.Exams;
using PositiveRate.Grader;

namespace PositiveRate.Courses;

/// <summary>
/// One course, read and checked from its folder. A malformed file refuses the whole course, with a message naming the file.
/// </summary>
public sealed class CoursePackage
{
    public const string ManifestFile = "manifest.json";
    private const string CourseFile = "course.json";
    private const string EntriesFile = "entries.json";
    private const string VariablesFile = "variables.json";
    private const string ChecklistsFile = "checklists.json";
    private const string ReferenceFile = "reference.json";
    private const string TheoryFile = "theory.json";
    private const string ExerciseFolder = "exercises";
    private const string LessonFolder = "lessons";
    private const string ExamFolder = "exams";

    /// <summary>Lesson files are read as strictly as exercises: a misspelt property is an error.</summary>
    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly Dictionary<string, ExerciseSpec> _exercises;
    private readonly Dictionary<string, Exam> _exams;

    /// <param name="folder">The course's folder, named by the course's id.</param>
    /// <exception cref="InvalidDataException">A file is missing or malformed, or the course doesn't fit together.</exception>
    public CoursePackage(string folder)
    {
        if (CourseLinks.First(folder) is { } link) throw new InvalidDataException($"'{link}' is a link. A course holds only plain files and folders.");

        Opened(folder, ManifestFile, stream => CourseFormat.Require(stream, ManifestFile));
        Manifest = Opened(folder, ManifestFile, stream => Parse<CourseManifest>(new StreamReader(stream).ReadToEnd(), ManifestFile));
        if (!Manifest.HasPlainId) throw new InvalidDataException($"{ManifestFile}: the id '{Manifest.Id}' {CourseIds.Rule}.");
        if (Manifest.DefaultVoice is { } voice && !CourseVoices.IsId(voice))
            throw new InvalidDataException($"{ManifestFile}: the default voice '{voice}' is not a voice's name, which is lower-case letters, digits, and dashes.");
        if (Manifest.Format < 1 || Manifest.Version < 1) throw new InvalidDataException($"{ManifestFile}: the format and the version are whole numbers from 1.");
        if (!CourseOrder.IsPlace(Manifest.Order)) throw new InvalidDataException($"{ManifestFile}: the order is a whole number from 1 to {CourseOrder.Highest}.");
        if (Manifest.Id != Path.GetFileName(Path.TrimEndingDirectorySeparator(folder))) throw new InvalidDataException($"{ManifestFile}: the id '{Manifest.Id}' must be the name of the course's folder.");

        Folder = folder;
        // The variables first: every other file is read with them put in, so everything after sees plain numbers and texts.
        Variables = Has(VariablesFile) ? Opened(folder, VariablesFile, stream => CourseVariables.Read(stream, VariablesFile)) : CourseVariables.None;
        var entries = Has(EntriesFile) ? SyllabusJson.ReadEntries(ResolvedStream(EntriesFile), EntriesFile) : new Dictionary<string, TaskSpec>();
        _exercises = CourseIds.ById(Files(folder, ExerciseFolder).Select(name => SyllabusJson.Read(Resolved(name), name, entries)), e => e.ExerciseId, "exercise");
        var lessons = Files(folder, LessonFolder).Select(Read<Lesson>).ToList();
        _exams = CourseIds.ById(Files(folder, ExamFolder).Select(name => ExamJson.Read(ResolvedStream(name), name)), e => e.Id, "exam");
        Curriculum = new Curriculum(Read<Course>(CourseFile), lessons, _exercises.Values, _exams.Keys);
        Checklists = Has(ChecklistsFile) ? Read<CourseChecklists>(ChecklistsFile) : null;
        Reference = Has(ReferenceFile) ? Read<CoursePage>(ReferenceFile) : null;
        Theory = Has(TheoryFile) ? Read<List<TheoryTopic>>(TheoryFile) : [];
        var problems = PageProblems(lessons).ToList();
        if (problems.Count > 0) throw new InvalidDataException(string.Join(" ", problems));

        Prompts = _exercises.Values.SelectMany(e => e.Tasks).SelectMany(t => t.Guide).Select(g => g.Say).ToHashSet();
    }

    public CourseManifest Manifest { get; }

    public string Folder { get; }

    public CourseVariables Variables { get; }

    /// <summary>Null when the course has none.</summary>
    public CourseChecklists? Checklists { get; }

    /// <summary>Null when the course has none.</summary>
    public CoursePage? Reference { get; }

    public IReadOnlyList<TheoryTopic> Theory { get; }

    /// <summary>The file to serve. Null when the course has no such picture.</summary>
    public string? Picture(string name)
    {
        if (!CourseFiles.IsPicture(name)) return null;

        var file = Path.Combine(Folder, CourseFiles.Folder, name);
        return File.Exists(file) ? file : null;
    }

    /// <summary>Read from the folder on every call (<see cref="CourseVoices"/>).</summary>
    public IReadOnlyList<CourseVoiceInfo> Voices => CourseVoices.In(Folder);

    /// <summary>
    /// A line's audio in one of the course's voices. Null when the course has no such voice, or the voice does not say the line.
    /// </summary>
    /// <param name="fileName">As <see cref="LineAudio.FileName"/> names it.</param>
    public string? Audio(string? voiceId, string fileName) =>
        voiceId is not null && CourseVoices.IsId(voiceId) ? Sound(Path.Combine(LineAudio.Folder, voiceId), fileName) : null;

    /// <summary>Asked after the chosen voice. Null when the course has no fallback audio of the line.</summary>
    public string? FallbackAudio(string fileName) => Sound(LineAudio.FallbackFolder, fileName);

    /// <summary>Only a name a line's audio can have is ever looked for, so nothing else in the folder is reached.</summary>
    private string? Sound(string folder, string fileName)
    {
        if (!LineAudio.IsName(fileName)) return null;

        return LineAudio.Find(Path.Combine(Folder, folder), fileName);
    }

    public string Id => Manifest.Id;

    public Curriculum Curriculum { get; }

    public IReadOnlyCollection<ExerciseSpec> All => _exercises.Values;

    public ExerciseSpec? Find(string exerciseId) => _exercises.GetValueOrDefault(exerciseId);

    public Exam? FindExam(string examId) => _exams.GetValueOrDefault(examId);

    /// <summary>A lesson of the Practice tab, whose drills start again by themselves.</summary>
    public bool IsDrill(string exerciseId) => Curriculum.Practice.Any(l => l.Id == exerciseId);

    /// <summary>Everything the instructor says in this course's exercises, as it is shown.</summary>
    public IReadOnlySet<string> Prompts { get; }

    /// <summary>As paths within the course, sorted by name. Junk (a Mac's <c>._name.json</c>) is skipped.</summary>
    private static IEnumerable<string> Files(string folder, string sub) =>
        Directory.Exists(Path.Combine(folder, sub))
            ? Directory.GetFiles(Path.Combine(folder, sub), "*.json").Select(Path.GetFileName).Where(file => !CourseJunk.Is(file!)).Select(file => $"{sub}/{file}").Order(StringComparer.Ordinal)
            : Enumerable.Empty<string>();

    /// <summary>Every file is checked by <see cref="CourseText"/> before it is read.</summary>
    private static T Opened<T>(string folder, string name, Func<Stream, T> read)
    {
        var file = Path.Combine(folder, name);
        if (!File.Exists(file)) throw new InvalidDataException($"{name} is missing.");

        using var stream = new MemoryStream(CourseText.Checked(File.ReadAllBytes(file), name));
        return read(stream);
    }

    private static void Opened(string folder, string name, Action<Stream> read) => Opened(folder, name, stream => { read(stream); return true; });

    private bool Has(string name) => File.Exists(Path.Combine(Folder, name));

    /// <summary>The file's JSON text, with the course's variables put in.</summary>
    private string Resolved(string name) => Opened(Folder, name, stream => Variables.Resolve(stream, name));

    private MemoryStream ResolvedStream(string name) => new(System.Text.Encoding.UTF8.GetBytes(Resolved(name)));

    private T Read<T>(string name) => Parse<T>(Resolved(name), name);

    private static T Parse<T>(string json, string name)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Strict) ?? throw new InvalidDataException($"{name} is empty.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{name}: {e.Message}", e);
        }
    }

    private IEnumerable<string> PageProblems(IReadOnlyCollection<Lesson> lessons)
    {
        var blocks = Reference?.Blocks ?? [];
        foreach (var problem in blocks.SelectMany(b => b.Problems())) yield return $"{ReferenceFile}: {problem}";
        foreach (var block in blocks.Where(b => b.Src is not null && CourseFiles.IsPicture(b.Src) && Picture(b.Src) is null)) yield return $"{ReferenceFile}: the picture '{block.Src}' isn't in the course's {CourseFiles.Folder} folder.";
        foreach (var set in (Checklists?.Sets ?? []).GroupBy(s => s.Id).Where(g => g.Count() > 1)) yield return $"{ChecklistsFile}: the set '{set.Key}' is there twice.";

        foreach (var id in Theory.GroupBy(t => t.Id).Where(g => g.Count() > 1).Select(g => g.Key)) yield return $"{TheoryFile}: the topic '{id}' is there twice.";
        foreach (var topic in Theory.Where(t => t.Figure is not null && Picture(t.Figure.Src) is null)) yield return $"{TheoryFile}: the picture '{topic.Figure!.Src}' of the topic '{topic.Id}' isn't in the course's {CourseFiles.Folder} folder.";
        // A course with theory topics names only topics it has. One without them may still name topics: they are then just words.
        var topics = Theory.Select(t => t.Id).ToHashSet();
        if (topics.Count > 0)
        {
            foreach (var lesson in lessons)
                foreach (var id in lesson.Theory.Where(id => !topics.Contains(id))) yield return $"Lesson '{lesson.Id}' names the theory topic '{id}', which the course doesn't have.";
            foreach (var section in Curriculum.Course.Stages.SelectMany(s => s.Sections))
                foreach (var id in section.Theory.Where(id => !topics.Contains(id))) yield return $"Section '{section.Id}' names the theory topic '{id}', which the course doesn't have.";
        }

        var figures = blocks.SelectMany(b => b.Figures ?? []).Select(f => f.Id).ToHashSet();
        var shown = blocks.Select(b => b.Id).OfType<string>().ToHashSet();
        foreach (var lesson in lessons)
        {
            foreach (var id in lesson.Targets.Where(id => !figures.Contains(id))) yield return $"Lesson '{lesson.Id}' points to the figure '{id}', which the reference page doesn't list.";
            if (lesson.Diagram is { } diagram && !shown.Contains(diagram)) yield return $"Lesson '{lesson.Id}' shows the block '{diagram}', which the reference page doesn't have.";
        }
    }
}
