using System.Text.RegularExpressions;

namespace PositiveRate.Connector;

/// <summary>Finds an X-Plane 12 install without being told where it is.</summary>
public static partial class XPlaneLocator
{
    private const string Folder = "X-Plane 12";

    /// <summary>An install is recognized by the airport data we read.</summary>
    public static bool IsInstall(string? path) =>
        !string.IsNullOrWhiteSpace(path) && !IsOnAnotherComputer(path) && File.Exists(Path.Combine(path, "Global Scenery", "Global Airports", "Earth nav data", "apt.dat"));

    /// <summary>
    /// A path that names another computer (<c>\\server\share</c>). It is refused before it is looked at: only looking would make
    /// Windows sign in to that computer as the student, and whoever runs it could keep what was sent.
    /// </summary>
    internal static bool IsOnAnotherComputer(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal) || (OperatingSystem.IsWindows() && path.StartsWith("//", StringComparison.Ordinal));

    public static string? Find() => Candidates().FirstOrDefault(IsInstall);

    /// <summary>Library folders listed in Steam's libraryfolders.vdf.</summary>
    public static IEnumerable<string> SteamLibraries(string vdf) =>
        PathEntry().Matches(vdf).Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));

    /// <summary>X-Plane's installer records each install, one path per line.</summary>
    public static IEnumerable<string> InstallRecord(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IEnumerable<string> Candidates()
    {
        foreach (var record in RecordFiles().Where(File.Exists))
        {
            foreach (var path in InstallRecord(ReadOrEmpty(record))) yield return path.TrimEnd('/', '\\');
        }

        foreach (var steam in SteamRoots())
        {
            yield return Path.Combine(steam, "steamapps", "common", Folder);

            var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            foreach (var library in SteamLibraries(ReadOrEmpty(vdf))) yield return Path.Combine(library, "steamapps", "common", Folder);
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Path.Combine(home, Folder);
        yield return Path.Combine(home, "Desktop", Folder);

        if (!OperatingSystem.IsWindows()) yield break;
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed).Select(d => d.Name))
        {
            yield return Path.Combine(drive, Folder);
            yield return Path.Combine(drive, "SteamLibrary", "steamapps", "common", Folder);
        }
    }

    private static IEnumerable<string> RecordFiles()
    {
        const string name = "x-plane_install_12.txt";
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows()) yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
        else if (OperatingSystem.IsMacOS()) yield return Path.Combine(home, "Library", "Preferences", name);
        else yield return Path.Combine(home, ".x-plane", name);
    }

    private static IEnumerable<string> SteamRoots()
    {
        if (OperatingSystem.IsWindows())
        {
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            yield break;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        yield return Path.Combine(home, ".steam", "steam");
        yield return Path.Combine(home, ".local", "share", "Steam");
    }

    private static string ReadOrEmpty(string file)
    {
        try
        {
            return File.ReadAllText(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex PathEntry();
}
