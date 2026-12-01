using System.IO.Compression;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PositiveRate.Protocol;

namespace PositiveRate.Server.Tests;

/// <summary>A real server on a free local port with its own empty data folder, and a stand-in connector that plays a recording to it.</summary>
public sealed class TestSchool : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly string _dataDir;
    private ClientWebSocket? _connector;

    public HttpClient Http { get; }

    private TestSchool(WebApplication app, string dataDir)
    {
        _app = app;
        _dataDir = dataDir;
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        Http = new HttpClient { BaseAddress = new Uri(address) };
    }

    public string DataDir => _dataDir;

    /// <summary>The id of the first of our courses, C172 PPL: First Solo, which the tests fly.</summary>
    public const string CourseId = "positive-rate-ppl";

    /// <summary>The id of C172 PPL: Advanced, an unfinished course kept in <c>drafts/</c>.</summary>
    public const string AdvancedCourseId = "positive-rate-ppl-advanced";

    /// <summary>The id of C172 PPL: Extreme conditions, listed between the other two: the short field, the lesson that fails the engine, and the crosswind lesson with a weather per part.</summary>
    public const string ExtremeCourseId = "positive-rate-ppl-extreme";

    /// <summary>The id of C172 PPL: Visual navigation, listed second: ground operations flown on the ground, switch by switch.</summary>
    public const string NavigationCourseId = "positive-rate-ppl-navigation";

    /// <summary>The id of C172 IFR: Instrument flying, listed after Visual navigation: flown by the panel alone, with levels-off graded against where a climb began.</summary>
    public const string InstrumentCourseId = "positive-rate-ifr";

    /// <summary>The folder of the checkout, found from where the tests run.</summary>
    public static string Checkout()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "PositiveRate.slnx"))) dir = dir.Parent;
        return dir.FullName;
    }

    public static string CoursesDir => Path.Combine(Checkout(), "courses");

    public static CoursePackage Course { get; } = new(Path.Combine(CoursesDir, CourseId));

    /// <summary>The folder of unfinished courses, which no school reads unless a test names it as its extra folder.</summary>
    public static string DraftsDir => Path.Combine(Checkout(), "drafts");

    public static CoursePackage Advanced { get; } = new(Path.Combine(DraftsDir, AdvancedCourseId));

    public static CoursePackage Extreme { get; } = new(Path.Combine(CoursesDir, ExtremeCourseId));

    public static CoursePackage Navigation { get; } = new(Path.Combine(CoursesDir, NavigationCourseId));

    public static CoursePackage Instrument { get; } = new(Path.Combine(CoursesDir, InstrumentCourseId));

    /// <summary>Our own courses by id. A rule of our courses is tested on each.</summary>
    public static IReadOnlyDictionary<string, CoursePackage> OurCourses { get; } = new Dictionary<string, CoursePackage> { [CourseId] = Course, [NavigationCourseId] = Navigation, [InstrumentCourseId] = Instrument, [ExtremeCourseId] = Extreme, [AdvancedCourseId] = Advanced };

    /// <summary>A second browser of the same student's: it has its own cookies, so the server sees another device.</summary>
    public HttpClient AnotherDevice() => new() { BaseAddress = Http.BaseAddress };

    /// <summary>A copy of the checkout's courses in the test's folder, for a school that adds, replaces, or removes courses: those write the main folder.</summary>
    public static string CopyOfCourses(string into)
    {
        foreach (var file in Directory.GetFiles(CoursesDir, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(into, Path.GetRelativePath(CoursesDir, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return into;
    }

    /// <param name="coursesDir">The folder of courses to teach. Left out, the checkout's own, which a test must then never change.</param>
    /// <param name="extraDir">The additional courses folder. Left out, there is none.</param>
    /// <param name="catalog">The catalog's address. Left out, the school has no catalog.</param>
    /// <param name="catalogHandler">What answers the school's requests to the catalog, in place of the network.</param>
    /// <param name="time">The school's clock. Left out, the system's.</param>
    /// <param name="reportsHandler">What answers when the school sends a problem report, in place of the network.</param>
    /// <param name="dataDir">A data folder that is there already, deleted with the school. Left out, a new empty one.</param>
    /// <param name="settings">More settings, such as where the voice packs or Piper are. Left out, the school has neither, and never looks for a Piper on the computer the tests run on.</param>
    public static async Task<TestSchool> StartAsync(string? coursesDir = null, string? extraDir = null, string? catalog = null, HttpMessageHandler? catalogHandler = null, TimeProvider? time = null, IReadOnlyDictionary<string, string?>? settings = null, string? dataDir = null, HttpMessageHandler? reportsHandler = null)
    {
        dataDir ??= Path.Combine(Path.GetTempPath(), "positiverate-tests-" + Guid.NewGuid().ToString("N"));
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Storage:DataDir"] = dataDir,
            ["Auth:Mode"] = "none",
            ["Courses:Dir"] = coursesDir ?? CoursesDir,
            ["Courses:ExtraDir"] = extraDir,
            ["Catalog:Address"] = catalog,
            ["Speech:LookForPiper"] = "false",
        });
        if (settings is not null) builder.Configuration.AddInMemoryCollection(settings);
        if (time is not null) builder.Services.AddSingleton(time);
        builder.Services.AddPositiveRateServer(builder.Configuration);
        if (catalogHandler is not null) builder.Services.AddHttpClient(CatalogHttp.ClientName).ConfigurePrimaryHttpMessageHandler(() => catalogHandler);
        if (reportsHandler is not null) builder.Services.AddHttpClient(ReportSender.ClientName).ConfigurePrimaryHttpMessageHandler(() => reportsHandler);
        var app = builder.Build();
        app.MapPositiveRateServer();
        await app.StartAsync();
        return new TestSchool(app, dataDir);
    }

    public static IReadOnlyList<TelemetrySample> Recording(string name)
    {
        using var gzip = new GZipStream(File.OpenRead(Path.Combine(Checkout(), "tests", "fixtures", "recordings", name + ".jsonl.gz")), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        var samples = new List<TelemetrySample>();
        while (reader.ReadLine() is { } line) samples.Add(JsonSerializer.Deserialize<TelemetrySample>(line, ProtocolInfo.Json)!);
        return samples;
    }

    public async Task<ClientWebSocket> ConnectAsync(int protocolVersion = ProtocolInfo.Version)
    {
        var socket = new ClientWebSocket();
        var url = new UriBuilder(Http.BaseAddress!) { Scheme = "ws", Path = "/ingest" }.Uri;
        await socket.ConnectAsync(url, CancellationToken.None);
        await SendAsync(socket, new HelloMessage(protocolVersion, "test", "Test aircraft"));
        _connector = socket;
        return socket;
    }

    public static Task SendAsync(ClientWebSocket socket, ConnectorMessage message) =>
        socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message, ProtocolInfo.Json), WebSocketMessageType.Text, true, CancellationToken.None);

    public static async Task<ServerMessage?> ReceiveAsync(ClientWebSocket socket)
    {
        var buffer = new byte[16 * 1024];
        var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
        return result.MessageType == WebSocketMessageType.Close ? null : JsonSerializer.Deserialize<ServerMessage>(buffer.AsSpan(0, result.Count), ProtocolInfo.Json);
    }

    /// <summary>Sends samples and waits until the server has taken in the last one.</summary>
    public async Task FlyAsync(ClientWebSocket socket, IEnumerable<TelemetrySample> samples)
    {
        TelemetrySample? last = null;
        foreach (var sample in samples)
        {
            await SendAsync(socket, new SampleMessage(sample));
            last = sample;
        }

        if (last is null) return;
        await UntilAsync(async () => (await LiveAsync()).TryGetProperty("simTimeS", out var t) && t.GetDouble() >= last.SimTimeS);
    }

    /// <summary>Steady straight-and-level flight at 10 samples a second, from the given sim time.</summary>
    public static IEnumerable<TelemetrySample> LevelFlight(double fromSimS, double seconds) =>
        Enumerable.Range(1, (int)(seconds * 10)).Select(i => new TelemetrySample
        {
            SimTimeS = fromSimS + i * 0.1, WallTimeMs = 1_700_000_000_000 + (long)((fromSimS + i * 0.1) * 1000),
            PitchDeg = 2, BankDeg = 0, VerticalSpeedFpm = 0, AirspeedKt = 105, AltitudeFtMsl = 3000, HeadingDegTrue = 90,
            ThrottleRatio = 0.7, SlipDeg = 0, OnGround = false, Paused = false, SimRate = 1, AircraftIcao = "C172",
        });

    public async Task<string> StartAsync(string exerciseId, bool autoEnd = false, bool climb = false)
    {
        var response = await Http.PostAsJsonAsync($"/api/courses/positive-rate-ppl/exercises/{exerciseId}/attempts", new { autoEnd, climb });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }

    public Task<JsonElement> AttemptAsync(string id) => Http.GetFromJsonAsync<JsonElement>($"/api/attempts/{id}");

    public Task<JsonElement> LiveAsync() => Http.GetFromJsonAsync<JsonElement>("/api/live");

    public static async Task UntilAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 400; i++)
        {
            if (await condition()) return;
            await Task.Delay(25);
        }

        throw new TimeoutException("The server never reached the expected state.");
    }

    public async ValueTask DisposeAsync()
    {
        _connector?.Dispose();
        Http.Dispose();
        await _app.StopAsync();
        await _app.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dataDir)) Directory.Delete(_dataDir, true);
    }
}
