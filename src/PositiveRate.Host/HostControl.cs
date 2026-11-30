using PositiveRate.Server;

namespace PositiveRate.Host;

/// <summary>CanQuit: the page offers to stop the program, for a school started with no window to close.</summary>
public sealed record HostInfo(bool CanQuit);

/// <summary>
/// Stopping the program from the page. A school started from a desktop launcher, such as the AppImage's, has no window to close,
/// so the launcher switches this on (<c>Host:QuitButton</c>). Mapped only by the program that runs the school on this computer.
/// </summary>
public static class HostControl
{
    public static void MapHostControl(this WebApplication app)
    {
        var canQuit = app.Configuration.GetValue("Host:QuitButton", false);
        app.MapGet("/api/host", () => new HostInfo(canQuit));
        app.MapPost("/api/host/quit", (LiveFlights live, IHostApplicationLifetime lifetime) =>
        {
            if (!canQuit) throw new NotFoundException();
            if (live.AnyRecording) throw new ConflictException("End the exercise in progress before quitting the school.");

            // The answer is sent first: stopping waits for the requests in progress.
            lifetime.StopApplication();
            return Results.NoContent();
        });
    }
}
