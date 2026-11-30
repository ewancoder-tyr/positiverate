using System.Text.Json;
using PositiveRate.Connector;
using PositiveRate.Server;

namespace PositiveRate.Host;

/// <summary>Where X-Plane is installed. The student's saved choice wins, then the configured path, then whatever can be found.</summary>
public sealed class XPlaneFolder
{
    private readonly string _file;
    private readonly string? _configured;

    public XPlaneFolder(string dataDir, string? configured)
    {
        _file = Path.Combine(dataDir, "connector.json");
        _configured = string.IsNullOrWhiteSpace(configured) ? null : configured;
        Location = Resolve(ReadSaved());
        Airports = new AirportDatabase(Location);
    }

    public string? Location { get; private set; }

    public AirportDatabase Airports { get; }

    /// <summary>Saves a folder and starts using it. Empty goes back to finding it automatically. False when it isn't an X-Plane install.</summary>
    public bool Set(string? path)
    {
        var chosen = string.IsNullOrWhiteSpace(path) ? null : path.Trim();
        if (chosen is not null && !XPlaneLocator.IsInstall(chosen)) return false;

        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        File.WriteAllText(_file, JsonSerializer.Serialize(new Saved(chosen)));
        Location = Resolve(chosen);
        Airports.Reload(Location);
        return true;
    }

    private string? Resolve(string? saved) =>
        new[] { saved, _configured }.FirstOrDefault(XPlaneLocator.IsInstall) ?? XPlaneLocator.Find();

    private string? ReadSaved()
    {
        try
        {
            return JsonSerializer.Deserialize<Saved>(File.ReadAllText(_file))?.XPlanePath;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private sealed record Saved(string? XPlanePath);
}

public sealed record XPlaneFolderStatus(string? Path, int Airports, bool Loading);

/// <summary>An empty path goes back to finding X-Plane automatically.</summary>
public sealed record XPlaneFolderRequest(string? Path);

public static class XPlaneFolderApi
{
    public static void MapXPlaneFolder(this WebApplication app)
    {
        app.MapGet("/api/connector/xplane-folder", (XPlaneFolder folder) => Status(folder));
        app.MapPut("/api/connector/xplane-folder", (XPlaneFolderRequest request, XPlaneFolder folder) => folder.Set(request.Path)
            ? Status(folder)
            : throw new InvalidRequestException("That folder doesn't look like X-Plane 12. Choose the folder that contains the X-Plane program."));
    }

    private static XPlaneFolderStatus Status(XPlaneFolder folder) => new(folder.Location, folder.Airports.Count, folder.Airports.IsLoading);
}
