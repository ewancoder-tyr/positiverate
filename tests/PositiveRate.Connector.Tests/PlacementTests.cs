using Xunit;

namespace PositiveRate.Connector.Tests;

/// <summary>Where on final the aircraft is placed: on a 3° path to the aiming point the set-up names, or to the usual one.</summary>
public class PlacementTests
{
    private const double FeetPerMeter = 3.28084;

    [Fact]
    public void Without_an_aiming_point_the_path_leads_a_thousand_feet_in_and_crosses_the_threshold_at_fifty_two_feet()
    {
        Assert.Equal(52.4, XPlanePositioner.PathHeightM(0, null) * FeetPerMeter, 1);
        Assert.Equal(689, XPlanePositioner.PathHeightM(2 * 1852, null) * FeetPerMeter, 0);
    }

    [Fact]
    public void A_short_field_landing_is_handed_the_path_to_its_own_point()
    {
        // To the numbers, 50 m in: over the threshold at 8.6 ft, inside the 5 to 65 ft the lesson grades, and 44 ft lower two miles out.
        Assert.Equal(8.6, XPlanePositioner.PathHeightM(0, 50) * FeetPerMeter, 1);
        Assert.Equal(645, XPlanePositioner.PathHeightM(2 * 1852, 50) * FeetPerMeter, 0);
    }

    [Theory]
    [InlineData(0.0, 30.0)]
    [InlineData(-200.0, 30.0)]
    [InlineData(5000.0, 600.0)]
    public void An_aiming_point_that_is_not_sane_is_brought_inside_the_limits(double asked, double used)
    {
        Assert.Equal(XPlanePositioner.PathHeightM(1000, used), XPlanePositioner.PathHeightM(1000, asked));
        // Never a path that meets the ground before the threshold: at least 5 ft over it.
        Assert.True(XPlanePositioner.PathHeightM(0, asked) * FeetPerMeter >= 5);
    }
}
