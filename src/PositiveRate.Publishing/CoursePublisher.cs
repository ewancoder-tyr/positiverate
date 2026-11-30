namespace PositiveRate.Publishing;

/// <param name="WorkFolder">A folder the publisher may fill and empty. On the catalog's volume, a finished archive is moved into place, not copied.</param>
/// <param name="EngineLines">
/// The lines every school speaks in every course. A course's voice may say them too, so checking its voice folder needs them.
/// They are the school's, so whoever hosts the publisher hands them in.
/// </param>
/// <param name="Opus">Given, a course is packed with its lines' audio as Opus (<see cref="OpusLines"/>), and listed for schools that play it. Left out, as mp3.</param>
public sealed record PublisherSettings(string WorkFolder, IReadOnlySet<string> EngineLines, TimeProvider? Clock = null, PublishLimits? Limits = null, OpusLines? Opus = null);

/// <summary>
/// Publishes a course into a catalog, in steps that each stand alone: take it in (<see cref="CourseIntake"/>), read it as a school does
/// (<see cref="CourseReader"/>), check its id and version against the catalog (<see cref="CatalogRules"/>), keep the voice its author gave
/// it (<see cref="CourseVoiceFolder"/>) and speak the rest as fallback audio (<see cref="VoiceCache"/>), write the archive (<see cref="CourseArchiveWriter"/>), read the archive back as a school
/// will (<see cref="PublishedArchive"/>), and list it (<see cref="CatalogFolder"/>). It knows no console and no person: a command-line tool
/// and an upload server call it alike, and what was wrong comes back as a result, never as an exception.
/// </summary>
public sealed class CoursePublisher(CatalogFolder catalog, VoiceCache voice, PublisherSettings settings)
{
    private readonly PublishLimits _limits = settings.Limits ?? PublishLimits.Default;
    private readonly TimeProvider _clock = settings.Clock ?? TimeProvider.System;

    /// <param name="source">A course folder or a course archive. It is not changed.</param>
    public async Task<PublishResult> PublishAsync(string source, bool official, CancellationToken ct)
    {
        var work = Path.Combine(settings.WorkFolder, "publish-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var claim = catalog.Claim();
            Directory.CreateDirectory(work);
            return await PublishAsync(source, official, work, ct);
        }
        catch (SpeechException e)
        {
            return PublishResult.Failed(e.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return PublishResult.Failed(e.Message);
        }
        finally
        {
            TryDelete(work);
        }
    }

    private async Task<PublishResult> PublishAsync(string source, bool official, string work, CancellationToken ct)
    {
        var taken = CourseIntake.Take(source, Path.Combine(work, "course"), _limits.Course);
        if (taken.Folder is not { } folder) return PublishResult.Refused(taken.Problem!);

        // Fallback audio is always the catalog's own: whatever the author sent under that name is thrown away before the course is read.
        var fallbackFolder = Path.Combine(folder, LineAudio.FallbackFolder);
        if (Directory.Exists(fallbackFolder)) Directory.Delete(fallbackFolder, true);
        if (File.Exists(fallbackFolder)) File.Delete(fallbackFolder);
        // So are the samples of its voices: they are cut from the voices here.
        var samplesFolder = Path.Combine(folder, VoiceSamples.Folder);
        if (Directory.Exists(samplesFolder)) Directory.Delete(samplesFolder, true);
        if (File.Exists(samplesFolder)) File.Delete(samplesFolder);

        var read = CourseReader.Read(folder);
        if (read.Course is not { } course) return PublishResult.Refused(read.Refused!.Problem);
        if (CatalogRules.Problem(catalog.Read(), course.Manifest, official) is { } notTaken) return PublishResult.Refused(notTaken);

        // The course's voices are kept, as far as they are the audio of lines the course says. Anything else in the folder a school would never play, so it is left out.
        var own = CourseVoiceFolder.Check(folder, CourseLines.Names(course, settings.EngineLines));
        if (own.Wrong is { } wrong) return PublishResult.Refused(wrong);
        foreach (var stray in own.Strays) Drop(Path.Combine(folder, LineAudio.Folder, stray));
        if (VoiceSplit.Problem(course) is { } noDefault) return PublishResult.Refused(noDefault);

        var lines = course.Prompts.Order(StringComparer.Ordinal).ToList();
        if (lines.Count > _limits.Lines) return PublishResult.Refused($"The course has {lines.Count} spoken lines, and the catalog speaks at most {_limits.Lines} for one course.");
        // Every line gets fallback audio, whatever the course's voices say: a voice need not say every line, and a student may choose none.
        var voicing = await voice.FillAsync([.. lines], fallbackFolder, ct);
        // Last, when the catalog carries Opus: the voices and the fallback audio alike, a third of their size as mp3.
        var opus = settings.Opus is null ? 0 : await settings.Opus.ConvertAsync(folder, ct);

        // The course keeps its default voice; every other voice becomes a separate download, with one line of each left in the course to hear it by.
        // The time is to the second: the index is read by people too.
        var now = DateTimeOffset.FromUnixTimeSeconds(_clock.GetUtcNow().ToUnixTimeSeconds());
        var voices = VoiceSplit.Split(course, [.. CourseLines.Of(course, settings.EngineLines).Select(line => line.Text).Distinct(StringComparer.Ordinal)], Path.Combine(work, "voices"));
        var apart = new List<(string File, CatalogVoice Voice)>();
        foreach (var one in voices.Where(one => one.Aside && one.Lines > 0))
        {
            var file = Path.Combine(work, VoiceArchive.Name(course.Id, course.Manifest.Version, one.Id));
            var said = VoiceArchive.Write(one.Folder, file, now);
            apart.Add((file, new CatalogVoice(one.Id, one.Label, Path.GetFileName(file), new FileInfo(file).Length, PublishedArchive.Sha256(file), said)));
        }

        VoiceSplit.WriteSamples(folder, voices, apart.ToDictionary(voice => voice.Voice.Id, voice => voice.Voice.Size));

        var name = CatalogFolder.ArchiveName(course.Id, course.Manifest.Version);
        var archive = Path.Combine(work, name);
        CourseArchiveWriter.Write(folder, archive, now);
        if (PublishedArchive.Problem(archive, Path.Combine(work, "check"), course.Manifest, lines) is { } unfit)
            return PublishResult.Failed($"The archive made of the course is not one a school would take, so nothing was published: {unfit}") with { Voice = voicing };

        // A package with fallback audio holds something a school of an earlier course format would not play, so it is listed for schools that do.
        // The same goes for a manifest that states the course's place in a list or that the course is unfinished: an earlier school would refuse it.

        var manifest = course.Manifest;
        var entry = new CatalogEntry(
            manifest.Id, manifest.Version, new[] { CourseFormat.Needed(manifest), voicing.Lines > 0 ? CourseFormat.FallbackVoice : 1, own.Lines > 0 ? CourseFormat.Voices : 1, own.Opus > 0 || opus > 0 ? CourseFormat.OpusAudio : 1, voices.Count > 0 ? CourseFormat.VoiceSamples : 1 }.Max(), manifest.Title, manifest.Summary, manifest.Author, manifest.Aircraft,
            course.Curriculum.Course.Stages.Count, course.Curriculum.Lessons.Count, official, name, new FileInfo(archive).Length, PublishedArchive.Sha256(archive), now,
            manifest.AircraftName, manifest.Licence, manifest.Order, manifest.Unfinished, apart.Count > 0 ? [.. apart.Select(voice => voice.Voice)] : null, manifest.DefaultVoice);
        catalog.Add(archive, entry, [.. apart.Select(voice => voice.File)]);
        return new PublishResult(PublishOutcome.Published, "", entry, voicing, own.Lines, own.Strays.Count);
    }

    private static void Drop(string entry)
    {
        if (Directory.Exists(entry)) Directory.Delete(entry, true);
        else File.Delete(entry);
    }

    /// <summary>What is left of a publish is deleted now, or by hand: it is named as the publisher's own.</summary>
    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
