using System.ComponentModel;
using System.Diagnostics;

namespace PositiveRate.Courses;

internal static class ProcessRun
{
    /// <summary>How many characters of a program's error output are kept for the message.</summary>
    private const int ShownErrors = 2000;

    /// <exception cref="SpeechException">The program could not be started, or ended with an error. The message has the end of what it wrote.</exception>
    public static async Task RunAsync(string program, IReadOnlyList<string> arguments, string? input, CancellationToken ct)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var process = Started(start);
        try
        {
            var errors = process.StandardError.ReadToEndAsync(ct);
            var output = process.StandardOutput.ReadToEndAsync(ct);
            if (input is not null) await process.StandardInput.WriteAsync(input.AsMemory(), ct);
            process.StandardInput.Close();
            await process.WaitForExitAsync(ct);
            await output;
            var said = await errors;
            if (process.ExitCode != 0)
                throw new SpeechException($"{Path.GetFileName(program)} ended with {process.ExitCode}: {(said.Length > ShownErrors ? said[^ShownErrors..] : said).Trim()}");
        }
        catch (Exception e) when (e is OperationCanceledException or IOException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            if (e is IOException) throw new SpeechException($"{Path.GetFileName(program)} stopped reading its input: {e.Message}", e);
            throw;
        }
    }

    /// <summary>Everything the program wrote, whatever it ended with: for asking a program what it is.</summary>
    /// <exception cref="SpeechException">The program could not be started.</exception>
    public static async Task<string> SaidAsync(string program, IReadOnlyList<string> arguments, CancellationToken ct)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var process = Started(start);
        try
        {
            process.StandardInput.Close();
            var errors = process.StandardError.ReadToEndAsync(ct);
            var output = process.StandardOutput.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);
            return await output + await errors;
        }
        catch (Exception e) when (e is OperationCanceledException or IOException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            if (e is IOException) return "";
            throw;
        }
    }

    private static Process Started(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start) ?? throw new SpeechException($"'{start.FileName}' could not be started.");
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            throw new SpeechException($"'{start.FileName}' could not be started: {e.Message}", e);
        }
    }
}
