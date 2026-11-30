using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PositiveRate.Site.Tests;

/// <summary>The real host on a free port, serving a made-up website and a made-up catalog from a temporary folder.</summary>
public sealed class TestSite : IAsyncDisposable
{
    private readonly WebApplication _app;

    /// <summary>The temporary folder: the website is its <c>web</c> folder, the catalog its <c>catalog</c> folder.</summary>
    public string Folder { get; }

    public HttpClient Http { get; }

    private TestSite(WebApplication app, string folder)
    {
        _app = app;
        Folder = folder;
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        Http = new HttpClient { BaseAddress = new Uri(address) };
    }

    /// <param name="files">What is on disk when the host starts, by path under the temporary folder.</param>
    public static Task<TestSite> StartAsync(params (string Path, string Content)[] files) => StartAsync(null, null, files);

    /// <param name="settings">More settings, such as the limits on reports.</param>
    /// <param name="time">The host's clock. Left out, the system's.</param>
    public static async Task<TestSite> StartAsync(IReadOnlyDictionary<string, string?>? settings, TimeProvider? time, params (string Path, string Content)[] files)
    {
        var folder = Path.Combine(Path.GetTempPath(), "positiverate-site-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        foreach (var (path, content) in files)
        {
            var file = Path.Combine(folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, content);
        }

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Site:WebRoot"] = Path.Combine(folder, "web"),
            ["Site:CatalogDir"] = Path.Combine(folder, "catalog"),
            ["Site:DownloadsDir"] = Path.Combine(folder, "downloads"),
            ["Site:ReportsDir"] = Path.Combine(folder, "reports"),
        });
        if (settings is not null) builder.Configuration.AddInMemoryCollection(settings);
        if (time is not null) builder.Services.AddSingleton(time);
        var app = builder.Build();
        app.MapPositiveRateSite();
        await app.StartAsync();
        return new TestSite(app, folder);
    }

    public async ValueTask DisposeAsync()
    {
        Http.Dispose();
        await _app.DisposeAsync();
        Directory.Delete(Folder, true);
    }
}
