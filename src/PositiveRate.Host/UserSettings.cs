namespace PositiveRate.Host;

/// <summary>
/// The student's settings file, read over <c>appsettings.json</c>. For a program whose folder can't be written, such as an AppImage,
/// the launcher names one in the user's folder (<c>Host:SettingsFile</c>). It need not exist. The command line still wins over it.
/// </summary>
public static class UserSettings
{
    public static void Add(ConfigurationManager config, string[] args)
    {
        if (config["Host:SettingsFile"] is not { Length: > 0 } file) return;

        config.AddJsonFile(Path.GetFullPath(file), optional: true, reloadOnChange: false);
        config.AddCommandLine(args);
    }
}
