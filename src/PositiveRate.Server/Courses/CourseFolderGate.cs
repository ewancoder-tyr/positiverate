namespace PositiveRate.Server;

/// <summary>
/// One change to the files of the course folders at a time. Whoever writes into a course folder holds it while writing: the installer for a
/// whole course, the course's voice for one line's audio. So a course is never moved aside while audio is being put into it.
/// </summary>
public sealed class CourseFolderGate : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public void Dispose() => _gate.Dispose();

    /// <summary>Disposing what comes back opens the gate again.</summary>
    public async Task<IDisposable> EnterAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        return new Held(_gate);
    }

    /// <summary>Disposing what comes back opens the gate again.</summary>
    public IDisposable Enter()
    {
        _gate.Wait();
        return new Held(_gate);
    }

    private sealed class Held(SemaphoreSlim gate) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0) gate.Release();
        }
    }
}
