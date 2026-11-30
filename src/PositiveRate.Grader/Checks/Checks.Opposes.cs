using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// Counts the movements of the gate field (for example roll rate past GateRate) during which the field swung the other way
/// by at least Target (for example sideslip away from the roll: adverse yaw).
/// </summary>
[SpecType("opposes", "During at least 'min' movements of the gate field, the field swings the opposite way by at least the target: adverse yaw in a roll.")]
public sealed record OpposesCheck : FieldCheck
{
    private const double MinMovementSeconds = 0.3;

    /// <summary>Pauses shorter than this join into one movement, so one slow roll counts once.</summary>
    private const double MovementGapSeconds = 1.5;

    public required TelemetryField GateField { get; init; }
    public double GateRate { get; init; }
    public double Target { get; init; }
    public double Min { get; init; } = 1;

    /// <summary>With an end field, only movements that end with it at least EndMin the same way count: roll-ins, not roll-outs to wings level.</summary>
    public TelemetryField? EndField { get; init; }
    public double? EndMin { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var needed = (int)Min;
        var expected = $"In at least {needed} movements";
        var samples = Samples(context);
        if (!samples.Any(s => GateField.Read(s) is not null && Field.Read(s) is not null)) return NotReported(expected);

        var (movements, opposed) = Count(samples);
        return Result(expected, $"Seen in {opposed} of {movements}", opposed >= needed ? CheckStatus.Pass : CheckStatus.Fail, Closeness(needed, Math.Max(opposed, 0.001)));
    }

    private (int Movements, int Opposed) Count(IReadOnlyList<TelemetrySample> samples)
    {
        var movements = 0;
        var opposed = 0;
        var direction = 0;
        double start = 0, lastActive = 0, swing = 0;
        TelemetrySample? last = null;

        void Close()
        {
            var counts = direction != 0 && lastActive - start >= MinMovementSeconds
                && (EndField is null || (last is not null && EndField.Read(last) is { } end && end * direction >= (EndMin ?? 0)));
            if (counts)
            {
                movements++;
                if (swing >= Target) opposed++;
            }

            direction = 0;
            swing = 0;
        }

        foreach (var sample in samples)
        {
            var now = GateField.Read(sample) is { } rate && Math.Abs(rate) >= GateRate ? Math.Sign(rate) : 0;
            if (direction != 0 && (now == -direction || (now == 0 && sample.SimTimeS - lastActive > MovementGapSeconds))) Close();
            if (now != 0)
            {
                if (direction == 0)
                {
                    direction = now;
                    start = sample.SimTimeS;
                }

                lastActive = sample.SimTimeS;
            }

            if (direction != 0)
            {
                if (Field.Read(sample) is { } value) swing = Math.Max(swing, -value * direction);
                last = sample;
            }
        }

        Close();
        return (movements, opposed);
    }
}
