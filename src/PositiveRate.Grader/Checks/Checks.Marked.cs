namespace PositiveRate.Grader;

[SpecType("manual", "Can't be measured: the student answers yes or no in the debrief.")]
public sealed record ManualCheck : CheckSpec
{
    public string? Text { get; init; }

    protected override CheckResult Measure(CheckContext context) =>
        Result(Text ?? "Confirm it yourself", "Not measured", CheckStatus.Manual, null);
}

[SpecType("returned", "The task was flown to its end before the recording stopped.")]
public sealed record ReturnedCheck : CheckSpec
{
    public string? Text { get; init; }

    protected override CheckResult Measure(CheckContext context) =>
        PassOrFail(Text ?? "", context.Finished ? "Held" : "Not held before recording ended", context.Finished);
}

[SpecType("duration", "The established stretch lasted at least the limit, in seconds.")]
public sealed record DurationCheck : ScopedCheck
{
    public required double Limit { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var required = Limit / context.Strictness.For(Category);
        var samples = Samples(context);
        // A stretch between steps, or of one step, that hasn't been flown yet has nothing in it to time.
        if (samples.Count == 0) return Result($"At least {Whole(required)} s", "Not measured", CheckStatus.NotChecked, null);

        var seconds = samples[^1].SimTimeS - samples[0].SimTimeS;
        if (seconds >= required) context.Milestones.Add("held");
        return Result($"At least {Whole(required)} s", $"{Whole(seconds)} s", seconds >= required ? CheckStatus.Pass : CheckStatus.Fail, Closeness(required, Math.Max(seconds, 0.001)));
    }
}
