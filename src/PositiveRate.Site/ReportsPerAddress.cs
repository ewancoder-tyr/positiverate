using System.Collections.Concurrent;

namespace PositiveRate.Site;

/// <summary>
/// How many reports one address may send in an hour. Every try counts, refused ones too, so an address that is refused can't keep
/// the host busy either. Kept in memory: a restart forgets, which only lets an hour's worth through again.
/// </summary>
public sealed class ReportsPerAddress(int anHour, TimeProvider time)
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _tries = new();

    /// <returns>False when the address has had its hour's worth.</returns>
    public bool Allows(string address)
    {
        var now = time.GetUtcNow();
        // An address that has been quiet for an hour is forgotten, so the list never grows past an hour of callers.
        foreach (var (known, at) in _tries)
        {
            lock (at)
            {
                while (at.Count > 0 && now - at.Peek() >= Window) at.Dequeue();
                if (at.Count == 0 && known != address) _tries.TryRemove(known, out _);
            }
        }

        var tries = _tries.GetOrAdd(address, _ => new Queue<DateTimeOffset>());
        lock (tries)
        {
            if (tries.Count >= anHour) return false;

            tries.Enqueue(now);
            return true;
        }
    }
}
