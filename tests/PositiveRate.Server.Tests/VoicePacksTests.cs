using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>The school's own audio is the fallback pack alone, and the school says which voice is offered first.</summary>
public sealed class VoicePacksTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-voices-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private VoicePacks Packs(string? fallback)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Speech:PackDir"] = _root,
            ["Speech:DefaultVoice"] = "us",
            ["Speech:FallbackVoice"] = fallback,
        }).Build();
        return new VoicePacks(config, new Environment(_root));
    }

    private void Voice(string id, params string[] lines)
    {
        Directory.CreateDirectory(Path.Combine(_root, id));
        File.WriteAllText(Path.Combine(_root, id, "pack.json"), "{}");
        foreach (var line in lines) File.WriteAllText(Path.Combine(_root, id, Line(line) + ".mp3"), id);
    }

    private static string Line(string text) => LineAudio.FileName(text);

    [Fact]
    public void The_fallback_pack_has_a_line_or_has_not_and_no_other_folder_beside_it_is_asked()
    {
        Voice("us", "A", "B");
        Voice("piper", "A", "C");
        var packs = Packs("piper");

        Assert.Equal("piper", File.ReadAllText(packs.Fallback(Line("A"))!));
        Assert.Equal("piper", File.ReadAllText(packs.Fallback(Line("C"))!));
        // A folder of recordings beside the fallback is nothing to the school: recorded voices are a course's.
        Assert.Null(packs.Fallback(Line("B")));
        Assert.Null(packs.Fallback("../us/" + Line("B")));
    }

    [Fact]
    public void Without_a_fallback_pack_the_school_has_no_audio_of_its_own()
    {
        Voice("us", "A");
        Voice("piper", "B");

        Assert.Null(Packs(null).Fallback(Line("B")));
        Assert.Null(Packs("missing").Fallback(Line("B")));
        Assert.Null(Packs("..").Fallback(Line("B")));
    }

    [Fact]
    public void Voices_are_offered_the_default_one_first_then_by_name()
    {
        var offered = Packs("piper").InOrder([new VoiceInfo("uk", "British"), new VoiceInfo("mine", "mine"), new VoiceInfo("us", "American")]);

        Assert.Equal(["us", "mine", "uk"], offered.Select(voice => voice.Id));
    }

    private sealed class Environment(string root) : IWebHostEnvironment
    {
        public string ContentRootPath { get; set; } = root;
        public string WebRootPath { get; set; } = root;
        public string ApplicationName { get; set; } = "tests";
        public string EnvironmentName { get; set; } = "Test";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
