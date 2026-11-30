using System.Globalization;

namespace PositiveRate.Publish;

/// <summary>
/// The publishing pipeline for somebody at a command line: it reads the arguments, calls the pipeline (<see cref="CoursePublisher"/>,
/// <see cref="CatalogFolder"/>), and says what came of it. Nothing about a course or the catalog is decided here.
/// </summary>
/// <param name="engineLines">The lines every school speaks in every course.</param>
/// <param name="speaker">Makes the speaker from where Piper is. A test gives its own.</param>
public sealed class PublishTool(TextWriter output, TextWriter errors, IReadOnlySet<string> engineLines, Func<PiperOptions, ILineSpeaker> speaker)
{
    public const int Done = 0;

    /// <summary>The course was refused, or the publishing failed. Nothing was changed.</summary>
    public const int NotDone = 1;

    /// <summary>The command line was not understood.</summary>
    public const int Misused = 2;

    private const string Usage = """
        Publishes courses into a catalog folder, which any static web server can serve.

          publish <course folder or archive> --catalog <folder> [--official]
                  [--piper <program>] [--voice-model <file>] [--lame <lame or ffmpeg>]
                  [--cache <folder>] [--work <folder>] [--opus <kbit/s>] [--ffmpeg <program>]
              Reads the course as a school does, keeps its voices, speaks every line with Piper as the fallback, and adds it to the catalog.
              --official     the course is one of the school's own
              --piper        the Piper program (default: $PIPER, else tools/piper/piper/piper)
              --voice-model  the Piper voice (default: $PIPER_VOICE, else tools/piper/voice.onnx)
              --cache        where spoken lines are kept, for all courses (default: .voice-cache in the catalog)
              --work         where the course is worked on (default: .work in the catalog)
              --opus         pack the lines' audio as Opus at this bit rate, a third of the size (needs ffmpeg with libopus)
              --ffmpeg       the ffmpeg program that makes the Opus files (default: ffmpeg)
          ship <course folder> --to <folder> [--opus <kbit/s>] [--ffmpeg <program>] [--cache <folder>]
              Writes the course into <folder>/<its id> as a download of the school carries it, and as the catalog's
              archive holds it: with its default voice, one sample line of every voice, and no other voice.
              It speaks nothing and publishes nothing.
          unpublish <course id> <version> --catalog <folder>
              Takes one version of a course out of the catalog.
          list --catalog <folder>
              Lists what the catalog holds.

        Ends with 0 when it was done, 1 when a course was refused or the publishing failed, 2 when the command was not understood.
        """;

    /// <param name="here">The folder relative paths are read from.</param>
    /// <returns>The program's exit code.</returns>
    public async Task<int> RunAsync(IReadOnlyList<string> args, string here, CancellationToken ct)
    {
        try
        {
            return args.Count == 0 ? Misuse("No command was given.") : args[0] switch
            {
                "publish" => await PublishAsync(new Arguments([.. args.Skip(1)], "--official"), here, ct),
                "ship" => await ShipAsync(new Arguments([.. args.Skip(1)]), here, ct),
                "unpublish" => Unpublish(new Arguments([.. args.Skip(1)]), here),
                "list" => List(new Arguments([.. args.Skip(1)]), here),
                "help" or "--help" or "-h" => Help(),
                var other => Misuse($"'{other}' is not a command."),
            };
        }
        catch (ArgumentException e)
        {
            return Misuse(e.Message);
        }
        catch (OperationCanceledException)
        {
            errors.WriteLine("Stopped. Nothing was published.");
            return NotDone;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            errors.WriteLine(e.Message);
            return NotDone;
        }
    }

    private async Task<int> PublishAsync(Arguments arguments, string here, CancellationToken ct)
    {
        if (arguments.Unknown("--catalog", "--official", "--piper", "--voice-model", "--lame", "--cache", "--work", "--opus", "--ffmpeg") is { } unknown) return Misuse($"{unknown} is not an option of publish.");
        if (arguments.Words.Count != 1) return Misuse("publish takes one course folder or archive.");

        var catalog = Catalog(arguments, here);
        var piper = new PiperOptions(
            Path.GetFullPath(arguments.Value("--piper") ?? Environment.GetEnvironmentVariable("PIPER") ?? "tools/piper/piper/piper", here),
            Path.GetFullPath(arguments.Value("--voice-model") ?? Environment.GetEnvironmentVariable("PIPER_VOICE") ?? "tools/piper/voice.onnx", here),
            arguments.Value("--lame") ?? "lame");
        var cache = Path.GetFullPath(arguments.Value("--cache") ?? Path.Combine(catalog.Folder, ".voice-cache"), here);
        var work = Path.GetFullPath(arguments.Value("--work") ?? Path.Combine(catalog.Folder, ".work"), here);
        OpusLines? opus = null;
        if (arguments.Value("--opus") is { } rate)
        {
            if (!int.TryParse(rate, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var kbps) || kbps is < 6 or > 256)
                return Misuse("--opus takes a bit rate in kbit/s, from 6 to 256.");
            opus = new OpusLines(cache, new FfmpegOpus(arguments.Value("--ffmpeg") ?? "ffmpeg", kbps));
        }

        var publisher = new CoursePublisher(catalog, new VoiceCache(cache, speaker(piper)), new PublisherSettings(work, engineLines, Opus: opus));

        var result = await publisher.PublishAsync(Path.GetFullPath(arguments.Words[0], here), arguments.Has("--official"), ct);
        if (result.Entry is not { } entry)
        {
            errors.WriteLine(result.Outcome == PublishOutcome.Refused ? $"Refused: {result.Message}" : $"Failed: {result.Message}");
            return NotDone;
        }

        var voice = result.Voice!;
        output.WriteLine($"Published {Shown(entry)}.");
        output.WriteLine($"  {voice.Lines} lines have fallback audio: {voice.Spoken} spoken now, {voice.Lines - voice.Spoken} spoken before. Voice: {voice.Voice}.");
        if (result.OwnVoice > 0) output.WriteLine(result.OwnVoice == 1 ? "  1 audio file of the course's voices is kept." : $"  {result.OwnVoice} audio files of the course's voices are kept.");
        if (result.Dropped > 0) output.WriteLine($"  {result.Dropped} files in the course's voice folder name no line the course says and were left out.");
        output.WriteLine($"  {entry.Url}, {Megabytes(entry.Size)}, sha256 {entry.Sha256}");
        if (entry.DefaultVoice is { } own) output.WriteLine($"  It comes with the voice '{own}'.");
        foreach (var apart in entry.Voices ?? []) output.WriteLine($"  Voice '{apart.Id}' ({apart.Label}), {apart.Lines} lines: {apart.Url}, {Megabytes(apart.Size)}");
        return Done;
    }

    /// <summary>The course as a download of the school carries it: what <see cref="CoursePublisher"/> packs, without the fallback audio it would speak.</summary>
    private async Task<int> ShipAsync(Arguments arguments, string here, CancellationToken ct)
    {
        if (arguments.Unknown("--to", "--opus", "--ffmpeg", "--cache") is { } unknown) return Misuse($"{unknown} is not an option of ship.");
        if (arguments.Words.Count != 1) return Misuse("ship takes one course folder.");

        var to = Path.GetFullPath(arguments.Value("--to") ?? throw new ArgumentException("--to <folder> is needed: the folder the course is written into."), here);
        var work = Path.Combine(to, ".shipping-" + Guid.NewGuid().ToString("N"));
        try
        {
            var taken = CourseIntake.Take(Path.GetFullPath(arguments.Words[0], here), Path.Combine(work, "course"), PublishLimits.Default.Course);
            if (taken.Folder is not { } folder)
            {
                errors.WriteLine($"Refused: {taken.Problem}");
                return NotDone;
            }

            var samples = Path.Combine(folder, VoiceSamples.Folder);
            if (Directory.Exists(samples)) Directory.Delete(samples, true);
            var read = CourseReader.Read(folder);
            if (read.Course is not { } course || VoiceSplit.Problem(course) is not null)
            {
                errors.WriteLine($"Refused: {read.Refused?.Problem ?? VoiceSplit.Problem(read.Course!)}");
                return NotDone;
            }

            if (arguments.Value("--opus") is { } rate)
            {
                if (!int.TryParse(rate, NumberStyles.None, CultureInfo.InvariantCulture, out var kbps) || kbps is < 6 or > 256) return Misuse("--opus takes a bit rate in kbit/s, from 6 to 256.");
                var cache = Path.GetFullPath(arguments.Value("--cache") ?? Path.Combine(to, ".voice-cache"), here);
                await new OpusLines(cache, new FfmpegOpus(arguments.Value("--ffmpeg") ?? "ffmpeg", kbps)).ConvertAsync(folder, ct);
            }

            var voices = VoiceSplit.Split(course, [.. CourseLines.Of(course, engineLines).Select(line => line.Text).Distinct(StringComparer.Ordinal)], Path.Combine(work, "voices"));
            VoiceSplit.WriteSamples(folder, voices);
            var target = Path.Combine(to, course.Id);
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.Move(folder, target);
            output.WriteLine($"{course.Id} version {course.Manifest.Version} is in {target}: {(course.Manifest.DefaultVoice is { } own ? $"with the voice '{own}'" : "with no voice")}, and a sample of {voices.Count(voice => voice.Sample is not null)} voices.");
            return Done;
        }
        catch (SpeechException e)
        {
            errors.WriteLine($"Failed: {e.Message}");
            return NotDone;
        }
        finally
        {
            if (Directory.Exists(work)) Directory.Delete(work, true);
        }
    }

    private int Unpublish(Arguments arguments, string here)
    {
        if (arguments.Unknown("--catalog") is { } unknown) return Misuse($"{unknown} is not an option of unpublish.");
        if (arguments.Words.Count != 2 || !int.TryParse(arguments.Words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var version))
            return Misuse("unpublish takes a course id and a version.");

        var catalog = Catalog(arguments, here);
        using var claim = catalog.Claim();
        if (!catalog.Remove(arguments.Words[0], version))
        {
            errors.WriteLine($"The catalog has no version {version} of '{arguments.Words[0]}'.");
            return NotDone;
        }

        output.WriteLine($"Version {version} of '{arguments.Words[0]}' is out of the catalog.");
        return Done;
    }

    private int List(Arguments arguments, string here)
    {
        if (arguments.Unknown("--catalog") is { } unknown) return Misuse($"{unknown} is not an option of list.");
        if (arguments.Words.Count != 0) return Misuse("list takes no words.");

        var index = Catalog(arguments, here).Read();
        if (index.Courses.Count == 0) output.WriteLine("The catalog is empty.");
        foreach (var entry in index.Courses.OrderBy(c => c.Id, StringComparer.Ordinal).ThenBy(c => c.Version))
            output.WriteLine($"{Shown(entry)}, {entry.Stages} stages, {entry.Lessons} lessons, {Megabytes(entry.Size)}, published {entry.PublishedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC");
        return Done;
    }

    private static CatalogFolder Catalog(Arguments arguments, string here) =>
        new(Path.GetFullPath(arguments.Value("--catalog") ?? throw new ArgumentException("--catalog <folder> is needed: the folder the catalog is kept in."), here));

    private static string Shown(CatalogEntry entry) =>
        $"{entry.Id} version {entry.Version} ({(entry.Official ? "official" : "community")}, course format {entry.Format}): {entry.Title}";

    private static string Megabytes(long bytes) => (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";

    private int Help()
    {
        output.WriteLine(Usage);
        return Done;
    }

    private int Misuse(string why)
    {
        errors.WriteLine(why);
        errors.WriteLine();
        errors.WriteLine(Usage);
        return Misused;
    }
}
