namespace PositiveRate.Courses;

/// <summary>
/// Asks a program whether it is Piper. On some systems <c>piper</c> is another program altogether (a tool for gaming mice),
/// so a program found by its name is only taken for Piper when its own help names a voice model.
/// </summary>
public static class PiperProbe
{
    /// <summary>How long a program is given to say what it is.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    public static async Task<bool> IsPiperAsync(string program) => (await HelpAsync(program)).Contains("--model", StringComparison.Ordinal);

    /// <summary>Whether this Piper reads many lines as JSON in one run. One that does not is run once for each line.</summary>
    public static async Task<bool> TakesJsonAsync(string program) => (await HelpAsync(program)).Contains("--json-input", StringComparison.Ordinal);

    /// <summary>Empty when the program could not be run or did not answer in time.</summary>
    private static async Task<string> HelpAsync(string program)
    {
        using var patience = new CancellationTokenSource(Patience);
        try
        {
            return await ProcessRun.SaidAsync(program, ["--help"], patience.Token);
        }
        catch (Exception e) when (e is SpeechException or OperationCanceledException)
        {
            return "";
        }
    }
}
