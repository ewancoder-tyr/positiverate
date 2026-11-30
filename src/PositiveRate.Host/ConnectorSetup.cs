using PositiveRate.Connector;

namespace PositiveRate.Host;

public sealed class ConnectorService(ConnectorRunner runner) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => runner.RunAsync(stoppingToken);
}

public static class ConnectorSetup
{
    /// <summary>The connector still reaches the server only through its URL, over a real WebSocket, as it would from another machine.</summary>
    public static IServiceCollection AddConnector(this IServiceCollection services, IConfiguration config)
    {
        var folder = new XPlaneFolder(Required(config, "Storage:DataDir"), config["Connector:XPlanePath"]);
        services.AddHttpClient();
        services.AddSingleton(folder);
        services.AddSingleton<ITelemetrySource>(s => new XPlaneSource(
            Required(config, "Connector:XPlaneUrl"), s.GetRequiredService<IHttpClientFactory>().CreateClient(), folder.Airports));
        services.AddSingleton(new ConnectorOptions(Required(config, "Connector:ServerUrl"), config.GetValue<bool>("Connector:AllowSetUp"), config.GetValue<bool>("Connector:AllowWeather"), config.GetValue<bool>("Connector:AllowFailures"), config.GetValue<bool>("Connector:AllowStartFlight")));
        services.AddSingleton<ITerrainSource>(new XPlaneTerrain(() => folder.Location));
        services.AddSingleton<ConnectorRunner>();
        services.AddHostedService<ConnectorService>();
        return services;
    }

    private static string Required(IConfiguration config, string key) =>
        config[key] ?? throw new InvalidOperationException($"{key} is required.");
}
