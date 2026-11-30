namespace PositiveRate.Server;

/// <summary>The catalog's states, as the API says them.</summary>
public static class CatalogStates
{
    /// <summary>No address is set: the school has no catalog.</summary>
    public const string Off = "off";

    /// <summary>The catalog could not be read just now. The school runs as it does without one.</summary>
    public const string Unavailable = "unavailable";

    public const string Ok = "ok";
}

/// <summary>The catalog as it was last read: its index, or the reason it could not be read.</summary>
public sealed record CatalogReading(string State, CatalogIndex? Index = null, string? Problem = null);

/// <summary>
/// Reads the catalog's index on demand and keeps the answer for a short while, so opening a page again does not ask the catalog again.
/// Nothing is read at startup, and only the Courses page asks: a catalog that can't be reached costs the rest of the school nothing.
/// A failure is kept too, more briefly, so a catalog that is down is not asked on every visit.
/// </summary>
public sealed class CatalogReader(CatalogAddress address, CatalogHttp http, TimeProvider time) : IDisposable
{
    /// <summary>How long an index that was read is used before the catalog is asked again.</summary>
    public static readonly TimeSpan KeptFor = TimeSpan.FromMinutes(10);

    /// <summary>How long after a failure the catalog is left alone.</summary>
    public static readonly TimeSpan FailureKeptFor = TimeSpan.FromMinutes(1);

    /// <summary>One request to the catalog at a time: whoever asks meanwhile waits for it and takes its answer.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);
    private (CatalogReading Reading, DateTimeOffset Until)? _kept;

    public void Dispose() => _gate.Dispose();

    /// <param name="fresh">Whether to ask the catalog now, whatever is kept.</param>
    public async Task<CatalogReading> ReadAsync(bool fresh, CancellationToken ct)
    {
        if (!address.IsSet) return new CatalogReading(CatalogStates.Off);
        if (address.Index is not { } index) return new CatalogReading(CatalogStates.Unavailable, Problem: address.Problem);

        await _gate.WaitAsync(ct);
        try
        {
            if (!fresh && _kept is { } kept && time.GetUtcNow() < kept.Until) return kept.Reading;

            CatalogReading reading;
            try
            {
                reading = new CatalogReading(CatalogStates.Ok, await http.IndexAsync(index, ct));
            }
            catch (CatalogException e)
            {
                reading = new CatalogReading(CatalogStates.Unavailable, Problem: e.Message);
            }

            _kept = (reading, time.GetUtcNow() + (reading.Index is null ? FailureKeptFor : KeptFor));
            return reading;
        }
        finally
        {
            _gate.Release();
        }
    }
}
