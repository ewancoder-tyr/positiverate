using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using PositiveRate.Authoring;

namespace PositiveRate.Server;

public static partial class ServerSetup
{
    private const string LocalAuth = "none";

    public static IServiceCollection AddPositiveRateServer(this IServiceCollection services, IConfiguration config)
    {
        var dataDir = config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required.");
        var authMode = config["Auth:Mode"] ?? throw new InvalidOperationException("Auth:Mode is required.");
        if (authMode != LocalAuth) throw new InvalidOperationException($"Auth mode '{authMode}' isn't implemented yet.");

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ICurrentUser, LocalUser>();
        services.AddSingleton(_ => new SqliteDatabase(dataDir));
        services.AddSingleton<IFlightStore, SqliteFlightStore>();
        services.AddSingleton<IAttemptStore, SqliteAttemptStore>();
        services.AddSingleton<ILogbookStore, SqliteLogbookStore>();
        services.AddSingleton<IStudentStore, SqliteStudentStore>();
        services.AddSingleton<IExamStore, SqliteExamStore>();
        services.AddSingleton<ITelemetryStore>(_ => new DiskTelemetryStore(dataDir));
        services.AddSingleton<ITerrainStore>(_ => new DiskTerrainStore(dataDir));
        services.AddSingleton<TerrainTiles>();
        services.AddSingleton<CourseLibrary>();
        services.AddSingleton<CourseTrials>();
        services.AddSingleton<ShownCourses>();
        services.AddSingleton<CourseShelf>();
        services.AddSingleton<CourseFolderGate>();
        services.AddSingleton<CourseInstaller>();
        services.AddSingleton<CourseExporter>();
        CatalogHttp.Register(services);
        services.AddSingleton<CatalogAddress>();
        services.AddSingleton<CatalogHttp>();
        services.AddSingleton<CatalogReader>();
        services.AddSingleton<CatalogShelf>();
        services.AddSingleton<CatalogDownloader>();
        services.AddSingleton<CatalogVoiceDownloader>();
        services.AddSingleton<CourseVoiceShelf>();
        services.AddSingleton<EngineDescription>();
        services.AddSingleton<LiveFlights>();
        services.AddSingleton<LiveStates>();
        services.AddSingleton<ProfileService>();
        services.AddSingleton<StudentService>();
        services.AddSingleton<StudentData>();
        services.AddSingleton<IBackupStore, SqliteBackupStore>();
        services.AddSingleton<BackupWriter>();
        services.AddSingleton<BeforeRestore>();
        services.AddSingleton<StudentBackup>();
        ReportSender.Register(services);
        services.AddSingleton<ReportAddress>();
        services.AddSingleton<ReportSender>();
        services.AddSingleton<ProblemReports>();
        services.AddSingleton<ExamService>();
        services.AddSingleton<LessonExams>();
        services.AddSingleton<DeviceControl>();
        services.AddSingleton<AttemptSamples>();
        services.AddSingleton<AttemptService>();
        services.AddSingleton<RecordingChains>();
        services.AddSingleton<DebriefService>();
        services.AddSingleton<ComparisonService>();
        services.AddSingleton<PracticeService>();
        services.AddSingleton<MasteryService>();
        services.AddSingleton<VoicePacks>();
        services.AddSingleton<PiperSetup>();
        services.AddSingleton<SpeechService>();
        services.AddSingleton<CourseVoice>();
        services.AddSingleton<PiperVoicing>();
        services.AddSingleton<LogbookService>();
        services.AddSingleton<IngestEndpoint>();
        // The constructor is a separate module: these three lines and MapAuthoring below are all that tie it to the school.
        services.AddAuthoring();
        services.AddSingleton<IDraftPlace, SchoolDraftPlace>();
        services.AddSingleton<IAuthoringHost, SchoolAuthoringHost>();
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);
        // Recordings and the syllabus are large, repetitive JSON.
        services.AddResponseCompression(o => o.MimeTypes = ResponseCompressionDefaults.MimeTypes);
        return services;
    }

    public static void MapPositiveRateServer(this WebApplication app)
    {
        // Reads the courses now, not on the first request. A malformed one is refused and the school starts without it.
        app.Services.GetRequiredService<CourseLibrary>();
        // Opens the database now, which also closes off any recording the last run was cut off in.
        app.Services.GetRequiredService<IAttemptStore>();

        app.UseResponseCompression();
        app.UseWebSockets();
        app.UseNetworkHosts(app.Configuration);
        app.UseSameOriginGuard();
        app.UseDevices();
        app.UseApiErrors();
        app.Map("/ingest", (HttpContext context, IngestEndpoint ingest) => ingest.HandleAsync(context));

        var api = app.MapGroup("/api");
        api.MapLive();
        api.MapExercises();
        api.MapCourseInstall();
        api.MapCourseVoice();
        api.MapCatalog();
        api.MapAttempts();
        api.MapSchool();
        api.MapStudent();
        api.MapBackup();
        api.MapReports();
        api.MapExams();
        api.MapTerrain();
        api.MapAuthoring();

        ServeWebApp(app);
    }

    /// <summary>Serves the built web app when it is there, so one program is the whole school.</summary>
    private static void ServeWebApp(WebApplication app)
    {
        var webRoot = app.Configuration["Server:WebRoot"];
        if (string.IsNullOrEmpty(webRoot)) return;

        var fullRoot = Path.GetFullPath(webRoot, app.Environment.ContentRootPath);
        if (!Directory.Exists(fullRoot)) return;

        var files = new PhysicalFileProvider(fullRoot);
        // An address under /api that nothing answers is a mistake in the caller, not a page of the web app.
        app.MapFallback("/api/{**rest}", () => Results.NotFound());
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        // The replay's aircraft model is binary glTF, a type the default provider doesn't know.
        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".glb"] = "model/gltf-binary";
        app.UseStaticFiles(new StaticFileOptions { FileProvider = files, ContentTypeProvider = types, OnPrepareResponse = CacheByName });
        app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = files, OnPrepareResponse = CacheByName });
    }

    /// <summary>
    /// A built script, style sheet, or font has a hash in its name and never changes, so a browser may keep it for good.
    /// The rest, the page above all, is revalidated on every visit, so a new build is picked up at once.
    /// </summary>
    private static void CacheByName(StaticFileResponseContext file) =>
        file.Context.Response.Headers.CacheControl = HashedName().IsMatch(file.File.Name) ? "public, max-age=31536000, immutable" : "no-cache";

    [GeneratedRegex(@"-[A-Za-z0-9_-]{8}\.(js|css|woff2?)$")]
    private static partial Regex HashedName();
}
