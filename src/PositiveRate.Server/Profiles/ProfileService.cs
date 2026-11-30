using System.Text.Json;
using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

public sealed record StrictnessProfile(string Id, string Name, Dictionary<string, double> Multipliers);

/// <param name="Hardcore">No slips: any moment outside a step's targets starts its hold again.</param>
public sealed record ProfileSettings(string Active, List<StrictnessProfile> Profiles, bool Hardcore = false);

/// <summary>Each student's strictness profiles: how far the syllabus limits are tightened or relaxed.</summary>
public sealed class ProfileService(IStudentStore store)
{
    private const double MinMultiplier = 0.1;
    private const double MaxMultiplier = 5;

    private static readonly string Defaults = ReadDefaults();

    public ProfileSettings Get(string userId) =>
        JsonSerializer.Deserialize<ProfileSettings>(store.GetSettings(userId) ?? Defaults, ProtocolInfo.Json)!;

    public ProfileSettings Reset(string userId)
    {
        store.SaveSettings(userId, Defaults);
        return Get(userId);
    }

    public ProfileSettings Save(string userId, ProfileSettings settings)
    {
        if (settings.Profiles.Count == 0 || settings.Profiles.All(p => p.Id != settings.Active))
            throw new InvalidRequestException("Choose one of the profiles.");
        if (settings.Profiles.Any(p => p.Multipliers.Values.Any(m => m is < MinMultiplier or > MaxMultiplier)))
            throw new InvalidRequestException($"Multipliers must be between {MinMultiplier} and {MaxMultiplier}.");

        store.SaveSettings(userId, JsonSerializer.Serialize(settings, ProtocolInfo.Json));
        return Get(userId);
    }

    /// <summary>The profiles a new student starts with, as JSON. They belong to the school, not to a course.</summary>
    private static string ReadDefaults()
    {
        using var reader = new StreamReader(typeof(ProfileService).Assembly.GetManifestResourceStream("default-profiles.json")!);
        return reader.ReadToEnd();
    }

    /// <summary>What a check can be counted under: the categories the school's own profiles scale.</summary>
    public IReadOnlyList<string> Categories() =>
        [.. JsonSerializer.Deserialize<ProfileSettings>(Defaults, ProtocolInfo.Json)!.Profiles.SelectMany(p => p.Multipliers.Keys).Distinct()];

    public Strictness Active(string userId)
    {
        var settings = Get(userId);
        var profile = settings.Profiles.FirstOrDefault(p => p.Id == settings.Active) ?? settings.Profiles[0];
        return new Strictness(profile.Name, profile.Multipliers, Slips: !settings.Hardcore);
    }
}
