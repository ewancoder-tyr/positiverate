using PositiveRate.Connector;
using Xunit;

namespace PositiveRate.Connector.Tests;

public class XPlaneLocatorTests
{
    [Fact]
    public void Reads_library_paths_from_steam_on_windows_and_linux()
    {
        const string vdf = """
            "libraryfolders"
            {
                "0" { "path" "C:\\Program Files (x86)\\Steam" "label" "" }
                "1" { "path" "/mnt/games/steam" }
            }
            """;

        Assert.Equal([@"C:\Program Files (x86)\Steam", "/mnt/games/steam"], XPlaneLocator.SteamLibraries(vdf));
    }

    [Fact]
    public void Reads_each_recorded_install_including_windows_line_endings()
    {
        Assert.Equal([@"D:\X-Plane 12", @"E:\Other"], XPlaneLocator.InstallRecord("D:\\X-Plane 12\r\nE:\\Other\r\n"));
    }

    [Fact]
    public void Only_a_folder_with_airport_data_counts_as_x_plane()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            Assert.False(XPlaneLocator.IsInstall(dir));
            Assert.False(XPlaneLocator.IsInstall(null));

            var data = Path.Combine(dir, "Global Scenery", "Global Airports", "Earth nav data");
            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(data, "apt.dat"), "");

            Assert.True(XPlaneLocator.IsInstall(dir));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task An_empty_database_can_be_pointed_at_a_folder_later()
    {
        var airports = new AirportDatabase(null);

        Assert.Empty(await airports.AirportsAsync());
        Assert.Equal(0, airports.Count);

        airports.Reload(Path.GetTempPath());

        await airports.AirportsAsync();
        Assert.False(airports.IsLoading);
    }
}
