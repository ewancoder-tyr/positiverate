using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// One graded item of a task. Add a kind by deriving from this and naming it with <see cref="SpecTypeAttribute"/>.
/// </summary>
public abstract record CheckSpec
{
    public required string Id { get; init; }
    public required string Label { get; init; }

    /// <summary>Which strictness multiplier scales this check's limit: altitude, speed, attitude, heading, smoothness, or duration.</summary>
    public string? Category { get; init; }

    /// <summary>A recorded-only check reports what happened without passing or failing: either outcome teaches something.</summary>
    public bool Info { get; init; }

    /// <summary>
    /// Wider limits a miss can still pass within, as a note (<see cref="CheckStatus.Noted"/>): the check's own number properties with other values,
    /// such as <c>{ "limit": 150 }</c> or <c>{ "max": 80 }</c>, read with the same strictness and level. Left out, a miss fails. For an exercise
    /// flown alone and long, a check ride, where one small miss would otherwise lose the whole flight. Left off a check that must always pass.
    /// </summary>
    public IReadOnlyDictionary<string, double>? Relaxed { get; init; }

    /// <summary>Each check's copy with its relaxed limits, made once.</summary>
    private static readonly ConditionalWeakTable<CheckSpec, CheckSpec> RelaxedCopies = [];

    [JsonIgnore]
    public virtual IEnumerable<string> StepsReferenced => [];

    public CheckResult Evaluate(CheckContext context)
    {
        var result = Measure(context);
        if (Info && result.Status is CheckStatus.Pass or CheckStatus.Fail) return result with { Expected = "Recorded", Status = CheckStatus.NotChecked, Score = null };

        // A miss within the relaxed limits is a note: the same reading, judged against the wider limits. Its score stays the miss's.
        // A miss beyond them fails, and says the wider limits too, so the student sees how far it was from a note.
        if (result.Status != CheckStatus.Fail || Widened() is not { } wide) return result;
        var within = wide.Measure(context);
        return within.Status == CheckStatus.Pass
            ? result with { Expected = $"{result.Expected} (with a note: {within.Expected})", Status = CheckStatus.Noted }
            : result with { Expected = $"{result.Expected} (with a note: {within.Expected})" };
    }

    /// <summary>This check with its relaxed limits in place of its own. Null when it has none.</summary>
    /// <exception cref="InvalidDataException">A relaxed limit names something the check doesn't have, or a value it can't take.</exception>
    public CheckSpec? Widened() => Relaxed is null ? null : RelaxedCopies.GetValue(this, Widen);

    private static CheckSpec Widen(CheckSpec check)
    {
        // The check written out as an exercise writes it, the relaxed values put over its own, and read back: this works for any kind of check.
        var written = JsonSerializer.SerializeToNode(check, SyllabusJson.Options)!.AsObject();
        written.Remove("relaxed");
        foreach (var (name, value) in check.Relaxed!) written[name] = value;
        try
        {
            return written.Deserialize<CheckSpec>(SyllabusJson.Options) ?? throw new InvalidDataException($"check '{check.Id}' has relaxed limits that read as nothing.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"check '{check.Id}' has relaxed limits it can't take: {e.Message}", e);
        }
    }

    /// <summary>
    /// Where the reading of this moment stands against what the check allows, when the check is reading this moment and has a band to state:
    /// what the instructor watches, so a miss is named before the check is lost (<see cref="GradedBand"/>). Nothing otherwise.
    /// </summary>
    public virtual GoalStatus? Watched(CheckContext context) => null;

    /// <summary>The result while the task this check belongs to hasn't begun.</summary>
    public CheckResult NotStarted() => Result("", "Not started", CheckStatus.NotChecked, null);

    protected abstract CheckResult Measure(CheckContext context);

    protected CheckResult Result(string expected, string actual, CheckStatus status, double? score) => new(Id, Label, expected, actual, status, score);

    protected CheckResult PassOrFail(string expected, string actual, bool passed) =>
        Result(expected, actual, passed ? CheckStatus.Pass : CheckStatus.Fail, passed ? 100 : 0);

    protected CheckResult NotReported(string expected) => Result(expected, "Not reported by this aircraft", CheckStatus.NotChecked, null);

    protected CheckResult DoesNotApply(string expected) => Result(expected, "Does not apply here", CheckStatus.NotChecked, null);

    /// <summary>
    /// A measurement that should stay under a limit, scored by how close it came. The ideal scores 100, for where nobody can reach zero:
    /// the least space a turn takes, the shortest time a stop takes.
    /// </summary>
    protected CheckResult LowerIsBetter(string expected, double actual, string text, double limit, double ideal) =>
        Result(expected, text, actual <= limit ? CheckStatus.Pass : CheckStatus.Fail, Closeness(Math.Max(0, actual - ideal), limit - ideal));

    /// <summary>100 is perfect, 70 is exactly on the limit, 0 is twice the limit or worse.</summary>
    protected static double Closeness(double actual, double limit)
    {
        var ratio = limit <= 0 ? 1 : actual / limit;
        var score = ratio <= 1 ? 70 + 30 * (1 - ratio) : 70 * Math.Max(0, 2 - ratio);
        return Rounding.ToTenth(score);
    }

    protected static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);

    protected static string OneDecimal(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>A limit as it is: a tightened one keeps its second decimal (1.35, not 1.4), so a reading is never shown beside a rounded limit.</summary>
    protected static string Trimmed(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    protected static string Beside(double value, double bound, int decimals) => ReadingText.Beside(value, bound, decimals);

    /// <summary>A reading beside the nearer of two bounds it must lie between.</summary>
    protected static string Beside(double value, double low, double high, int decimals) =>
        ReadingText.Beside(value, Math.Abs(value - low) <= Math.Abs(value - high) ? low : high, decimals);
}

[JsonConverter(typeof(KebabEnumConverter<CheckScope>))]
public enum CheckScope
{
    Task,
    /// <summary>Only the stretch where the maneuver was established: the measured steps, or the steady part of a hold.</summary>
    Hold,
}

/// <summary>A check that looks at a stretch of the task: all of it, the established part, or one measured step.</summary>
public abstract record ScopedCheck : CheckSpec
{
    public CheckScope Scope { get; init; }

    /// <summary>Looks only at this measured step's held stretch.</summary>
    public string? Step { get; init; }

    /// <summary>
    /// With it, the stretch begins the moment this step was done and runs until Step is done, or to the end of the task:
    /// everything flown between two steps, not only where a step's conditions held. A stop is judged from the call to brake until standing still.
    /// </summary>
    public string? FromStep { get; init; }

    /// <summary>
    /// With it, only the moments of the stretch where all of these hold are read: no brakes while the nosewheel is off the ground,
    /// however long the step that ends the stretch takes to be done.
    /// </summary>
    public IReadOnlyList<ConditionSpec>? Where { get; init; }

    /// <summary>
    /// With it, only the first moment of the stretch that Where lets through is read: which wheels are on the ground at the very moment of
    /// touchdown, however soon after it the step that ends the stretch is done.
    /// </summary>
    public bool First { get; init; }

    [JsonIgnore]
    public override IEnumerable<string> StepsReferenced => new[] { Step, FromStep }.OfType<string>().Concat(Where?.SelectMany(c => c.StepsReferenced) ?? []);

    /// <summary>The stretch has its own start, which change is then measured from.</summary>
    protected bool OwnStart => Scope == CheckScope.Hold || Step is not null || FromStep is not null;

    protected IReadOnlyList<TelemetrySample> Samples(CheckContext context) => Kept(context, Stretch(context));

    /// <summary>
    /// The stretch was flown to its end, and none of it is what Where asks for: a check made only below some field elevation, at a higher field.
    /// The check does not apply there, which is not the aircraft failing to report it.
    /// </summary>
    protected bool LeftOut(CheckContext context) =>
        Where is { Count: > 0 } && (Step is null || context.StepEnds?.ContainsKey(Step) == true)
        && Stretch(context).Count > 0 && Samples(context).Count == 0;

    private IReadOnlyList<TelemetrySample> Stretch(CheckContext context) =>
        FromStep is not null ? Between(context)
        : Step is not null && context.StepSamples is { } parts ? parts.GetValueOrDefault(Step) ?? []
        : Scope == CheckScope.Hold ? context.Established
        : context.Whole;

    /// <summary>The moments of the stretch that Where lets through, measured from the stretch's start; with First, only the first of them.</summary>
    private IReadOnlyList<TelemetrySample> Kept(CheckContext context, IReadOnlyList<TelemetrySample> stretch)
    {
        if (Where is not { Count: > 0 } where || stretch.Count == 0) return First ? stretch.Take(1).ToList() : stretch;

        var frame = new StepFrame(stretch[0], context.StepEnds ?? new Dictionary<string, TelemetrySample>());
        var kept = stretch.Where(s => where.All(c => c.Holds(s, frame)));
        return (First ? kept.Take(1) : kept).ToList();
    }

    /// <summary>Whether the stretch this check reads runs up to the sample being flown: the check is being decided now.</summary>
    protected bool ReadsNow(CheckContext context) =>
        context.Latest is { } latest && Samples(context) is { Count: > 0 } stretch && ReferenceEquals(stretch[^1], latest);

    /// <summary>Nothing until the first step is done. While the last is still being flown, everything so far.</summary>
    private List<TelemetrySample> Between(CheckContext context)
    {
        if (context.StepEnds is not { } ends || !ends.TryGetValue(FromStep!, out var from)) return [];

        var to = Step is not null && ends.TryGetValue(Step, out var end) ? end.SimTimeS : double.MaxValue;
        return context.Whole.Where(s => s.SimTimeS >= from.SimTimeS && s.SimTimeS <= to).ToList();
    }
}

public abstract record FieldCheck : ScopedCheck
{
    public required TelemetryField Field { get; init; }

    /// <summary>Written after numbers, with its own leading space where it needs one: " ft", "°".</summary>
    public string? Unit { get; init; }

    protected string UnitText => Unit ?? "";

    protected List<double> Readings(CheckContext context) =>
        Samples(context).Select(Field.Read).Where(v => v is not null).Select(v => v!.Value).ToList();

    /// <summary>Null unless the check is reading this moment.</summary>
    protected double? ReadingNow(CheckContext context) => ReadsNow(context) ? Field.Read(context.Latest!) : null;

    protected double? FirstReading(CheckContext context) => Samples(context).Select(Field.Read).FirstOrDefault(v => v is not null);
}

/// <summary>A field check with a limit that the strictness profile scales.</summary>
public abstract record LimitCheck : FieldCheck
{
    public required double Limit { get; init; }

    /// <summary>
    /// As good as it needs to be, which scores 100: nobody holds an altitude to the foot. Left out, only zero does.
    /// Not scaled by strictness, because it is the best the aircraft can do, not a limit.
    /// </summary>
    public double Ideal { get; init; }

    protected double ScaledLimit(CheckContext context) => Limit * context.Strictness.For(Category);

    protected CheckResult Scored(string expected, double actual, string text, double limit) => LowerIsBetter(expected, actual, text, limit, Ideal);

    /// <summary>Null until the step has been completed.</summary>
    protected double? AtEndOf(string step, CheckContext context) =>
        context.StepEnds is { } ends && ends.TryGetValue(step, out var at) ? Field.Read(at) : null;
}
