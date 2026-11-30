using System.Security.Cryptography;

namespace PositiveRate.Publishing;

/// <summary>
/// Turns the audio of a course's lines into Opus before the course is packed: every mp3 named as a line's audio in its voices and in its
/// fallback folder is replaced by an Opus file of the same name. Each mp3 is encoded once: the cache keeps the Opus file under the mp3's own
/// checksum, so the next version of a course encodes only what changed.
/// </summary>
/// <param name="cache">Where encoded lines are kept, for all courses.</param>
public sealed class OpusLines(string cache, IOpusEncoder encoder)
{
    /// <returns>How many lines' audio was turned into Opus.</returns>
    /// <exception cref="SpeechException">A line could not be encoded. The folder then holds both kinds.</exception>
    public async Task<int> ConvertAsync(string courseFolder, CancellationToken ct)
    {
        var kept = Path.Combine(cache, encoder.Name);
        Directory.CreateDirectory(kept);
        var lines = Folders(courseFolder).SelectMany(folder => new DirectoryInfo(folder).EnumerateFiles("*" + LineAudio.Extension))
            .Where(file => file.LinkTarget is null && LineAudio.IsName(Path.GetFileNameWithoutExtension(file.Name))).ToList();

        await Parallel.ForEachAsync(lines, ct, async (mp3, stop) =>
        {
            var encoded = Path.Combine(kept, Checksum(mp3.FullName) + LineAudio.OpusExtension);
            if (!File.Exists(encoded))
            {
                // Encoded under a temporary name and moved into place, so the cache never holds half a file.
                var partial = Path.Combine(kept, "." + Guid.NewGuid().ToString("N") + LineAudio.OpusExtension);
                try
                {
                    await encoder.EncodeAsync(mp3.FullName, partial, stop);
                    File.Move(partial, encoded, true);
                }
                finally
                {
                    if (File.Exists(partial)) File.Delete(partial);
                }
            }

            File.Copy(encoded, Path.ChangeExtension(mp3.FullName, LineAudio.OpusExtension), true);
            mp3.Delete();
        });

        return lines.Count;
    }

    private static IEnumerable<string> Folders(string courseFolder)
    {
        foreach (var voice in CourseVoices.In(courseFolder)) yield return CourseVoices.Folder(courseFolder, voice.Id);

        var fallback = Path.Combine(courseFolder, LineAudio.FallbackFolder);
        if (Directory.Exists(fallback)) yield return fallback;
    }

    private static string Checksum(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
}
