using Xunit;

namespace PositiveRate.Publishing.Tests;

/// <summary>A test that needs the real Piper and lame: passed over where the checkout has none (tools/piper is not in git).</summary>
public sealed class PiperFactAttribute : FactAttribute
{
    public static string Piper => Path.Combine(Scratch.CheckoutRoot(), "tools", "piper", "piper", "piper");

    public static string Model => Path.Combine(Scratch.CheckoutRoot(), "tools", "piper", "voice.onnx");

    public PiperFactAttribute()
    {
        if (!File.Exists(Piper) || !File.Exists(Model)) Skip = "Piper is not in tools/piper.";
        else if (!(Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Any(folder => File.Exists(Path.Combine(folder, "lame")))) Skip = "lame is not installed.";
    }
}

public sealed class PiperSpeakerTests : IDisposable
{
    private readonly Scratch _scratch = new();

    public void Dispose() => _scratch.Dispose();

    [PiperFact]
    public async Task Piper_and_lame_make_an_mp3_of_every_line()
    {
        var speaker = new PiperSpeaker(new PiperOptions(PiperFactAttribute.Piper, PiperFactAttribute.Model));
        var lines = new[] { "Climb at seventy five knots.", "Say \"ready\", then turn left." }.Select((text, i) => new LineToSpeak(text, _scratch.In($"{i}.mp3"))).ToList();

        await speaker.SpeakAsync(lines, CancellationToken.None);

        Assert.Matches("^[A-Za-z0-9-]+-[0-9a-f]{12}-48k$", speaker.Voice);
        foreach (var line in lines)
        {
            var audio = File.ReadAllBytes(line.File);
            Assert.True(audio.Length > 2000);
            // An mp3 begins with a frame's sync bits, or with an ID3 tag.
            Assert.True((audio[0] == 0xFF && (audio[1] & 0xE0) == 0xE0) || (audio[0] == 'I' && audio[1] == 'D' && audio[2] == '3'));
        }

        Assert.Equal(2, Directory.GetFiles(_scratch.Root).Length);
    }

    [PiperFact]
    public async Task One_line_is_spoken_as_a_wav_for_a_school_that_must_say_it_now()
    {
        var speaker = new PiperSpeaker(new PiperOptions(PiperFactAttribute.Piper, PiperFactAttribute.Model));

        await speaker.WavAsync("Climb at seventy five knots.", _scratch.In("now.wav"), CancellationToken.None);

        var audio = File.ReadAllBytes(_scratch.In("now.wav"));
        Assert.True(audio.Length > 2000);
        Assert.Equal("RIFF"u8.ToArray(), audio[..4]);
    }

    [PiperFact]
    public async Task Ffmpeg_makes_the_mp3_where_there_is_no_lame()
    {
        var ffmpeg = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Select(folder => Path.Combine(folder, "ffmpeg")).FirstOrDefault(File.Exists);
        if (ffmpeg is null) return;

        var speaker = new PiperSpeaker(new PiperOptions(PiperFactAttribute.Piper, PiperFactAttribute.Model, ffmpeg));
        var line = new LineToSpeak("Flaps up.", _scratch.In("flaps.mp3"));

        await speaker.SpeakAsync([line], CancellationToken.None);

        Assert.True(CourseVoiceFolder.LooksRight(line.File));
        Assert.Single(Directory.GetFiles(_scratch.Root));
    }

    [PiperFact]
    public async Task The_real_piper_says_what_it_is_and_another_program_does_not()
    {
        Assert.True(await PiperProbe.IsPiperAsync(PiperFactAttribute.Piper));
        Assert.True(await PiperProbe.TakesJsonAsync(PiperFactAttribute.Piper));
        Assert.False(await PiperProbe.IsPiperAsync(_scratch.In("no-such-program")));
    }

    [Fact]
    public async Task A_piper_that_is_not_there_is_an_error_that_says_so()
    {
        var model = _scratch.In("voice.onnx");
        File.WriteAllText(model, "not a model");
        var speaker = new PiperSpeaker(new PiperOptions(_scratch.In("no-piper"), model));

        var failed = await Assert.ThrowsAsync<SpeechException>(() => speaker.SpeakAsync([new LineToSpeak("One.", _scratch.In("one.mp3"))], CancellationToken.None));

        Assert.Contains("could not be started", failed.Message, StringComparison.Ordinal);
        Assert.StartsWith("piper-", speaker.Voice, StringComparison.Ordinal);
    }

    [Fact]
    public void A_voice_model_that_is_not_there_is_an_error_that_says_so()
    {
        var speaker = new PiperSpeaker(new PiperOptions("piper", _scratch.In("no-voice.onnx")));

        Assert.Contains("voice model", Assert.Throws<SpeechException>(() => speaker.Voice).Message, StringComparison.Ordinal);
    }
}
