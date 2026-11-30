using PositiveRate.Protocol;

namespace PositiveRate.Connector;

/// <summary>
/// The table is the complete list of what can be failed: a system that isn't in it is refused.
/// An aircraft that models a system itself, such as REP's engine, may ignore X-Plane's failure.
/// </summary>
internal sealed class XPlaneFailures(XPlaneApi api)
{
    /// <summary>X-Plane's failure states: 0 always works, 6 is inoperative now. The states between fail at a time, speed, or height.</summary>
    private const int Working = 0;
    private const int Inoperative = 6;

    private static readonly Dictionary<SimSystem, string> Datarefs = new()
    {
        [SimSystem.Engine] = "sim/operation/failures/rel_engfai0",
        [SimSystem.EngineFire] = "sim/operation/failures/rel_engfir0",
        [SimSystem.FuelBlockage] = "sim/operation/failures/rel_fuel_block0",
        [SimSystem.MagnetoLeft] = "sim/operation/failures/rel_magLFT0",
        [SimSystem.MagnetoRight] = "sim/operation/failures/rel_magRGT0",
        [SimSystem.PitotTube] = "sim/operation/failures/rel_pitot",
        [SimSystem.StaticPort] = "sim/operation/failures/rel_static",
        [SimSystem.VacuumPump] = "sim/operation/failures/rel_vacuum",
        [SimSystem.Alternator] = "sim/operation/failures/rel_genera0",
        [SimSystem.Battery] = "sim/operation/failures/rel_batter0",
        [SimSystem.AirspeedIndicator] = "sim/operation/failures/rel_ss_asi",
        [SimSystem.AttitudeIndicator] = "sim/operation/failures/rel_ss_ahz",
        [SimSystem.Altimeter] = "sim/operation/failures/rel_ss_alt",
        [SimSystem.VerticalSpeedIndicator] = "sim/operation/failures/rel_ss_vvi",
        [SimSystem.HeadingIndicator] = "sim/operation/failures/rel_ss_dgy",
        [SimSystem.TurnCoordinator] = "sim/operation/failures/rel_ss_tsi",
        [SimSystem.Flaps] = "sim/operation/failures/rel_flap_act",
        [SimSystem.ElevatorTrim] = "sim/operation/failures/rel_trim_elv",
        [SimSystem.Com1] = "sim/operation/failures/rel_com1",
        [SimSystem.WindShear] = "sim/operation/failures/rel_wind_shear",
    };


    public Task FailAsync(IReadOnlyList<SimSystem> systems, CancellationToken ct) => SetAsync(systems, Inoperative, ct);

    public Task RepairAsync(IReadOnlyList<SimSystem> systems, CancellationToken ct) => SetAsync(systems, Working, ct);

    /// <exception cref="InvalidOperationException">A system isn't one this connector can fail. Nothing was changed.</exception>
    private async Task SetAsync(IReadOnlyList<SimSystem> systems, int state, CancellationToken ct)
    {
        var unknown = systems.Where(s => !Datarefs.ContainsKey(s)).ToList();
        if (unknown.Count > 0) throw new InvalidOperationException($"This connector can't fail {string.Join(", ", unknown)}.");

        foreach (var system in systems) await api.WriteAsync(Datarefs[system], state, ct);
    }
}
