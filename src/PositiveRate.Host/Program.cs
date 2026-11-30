using PositiveRate.Host;
using PositiveRate.Server;

// A release is a folder holding the program and the web app. All its paths are relative to that folder,
// wherever the program is started from.
var packaged = File.Exists(Path.Combine(AppContext.BaseDirectory, "web", "index.html"));
if (packaged) Directory.SetCurrentDirectory(AppContext.BaseDirectory);

try
{
    var builder = WebApplication.CreateBuilder(args);
    UserSettings.Add(builder.Configuration, args);
    // Started again while it runs, as by a second double-click: the school that is running is opened instead.
    if (packaged && await StartupNotice.OpenRunningAsync(builder.Configuration)) return 0;

    builder.Services.AddPositiveRateServer(builder.Configuration);
    var connector = builder.Configuration.GetValue<bool>("Connector:Enabled");
    if (connector) builder.Services.AddConnector(builder.Configuration);

    var app = builder.Build();
    app.MapPositiveRateServer();
    app.MapHostControl();
    if (connector) app.MapXPlaneFolder();
    if (packaged) StartupNotice.ShowWhenStarted(app);
    app.Run();
    return 0;
}
catch (Exception e) when (packaged)
{
    // A double-clicked program's window would close before the problem could be read.
    StartupNotice.ShowFailure(e);
    return 1;
}
