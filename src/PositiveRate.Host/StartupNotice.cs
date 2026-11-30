using System.Diagnostics;
using PositiveRate.Server;

namespace PositiveRate.Host;

/// <summary>What a student who double-clicked the program sees in its window: where the school is running, or why it couldn't start.</summary>
public static class StartupNotice
{
    public static void ShowWhenStarted(WebApplication app) => app.Lifetime.ApplicationStarted.Register(() =>
    {
        var listening = Listening(app.Urls.First());
        var url = Local(app.Urls.First());
        Console.WriteLine();
        Console.WriteLine($"Positive Rate is running at {url}");
        foreach (var address in NetworkHosts.OpenToNetwork(app.Urls.First()) ? NetworkHosts.Addresses() : [])
            Console.WriteLine($"On a phone or tablet on the same network: {listening.Scheme}://{address}:{listening.Port}");
        Console.WriteLine(app.Configuration.GetValue("Host:QuitButton", false)
            ? "To stop the school, press Quit on its Profile page, or close this window."
            : "Keep this window open while you fly. Close it to stop the school.");
        Console.WriteLine();
        if (app.Configuration.GetValue("Host:OpenBrowser", false)) OpenBrowser(url);
    });

    /// <summary>The address the school listens on, with a name in place of a wildcard host.</summary>
    private static UriBuilder Listening(string urls) =>
        new(urls.Split(';')[0].Replace("*", "localhost", StringComparison.Ordinal).Replace("+", "localhost", StringComparison.Ordinal));

    /// <summary>Whatever addresses of this computer the school listens on, on this computer it is opened by name.</summary>
    public static string Local(string urls)
    {
        var listening = Listening(urls);
        return new UriBuilder(listening.Scheme, "localhost", listening.Port).Uri.ToString();
    }

    /// <summary>
    /// True when a school already answers at the address this one would listen on, as after a second double-click on the launcher:
    /// that one is opened instead. Asked before starting: nothing answering costs a refused connection.
    /// </summary>
    public static async Task<bool> OpenRunningAsync(IConfiguration config)
    {
        if (config["Urls"] is not { Length: > 0 } urls) return false;

        var url = Local(urls);
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            using var answer = await http.GetAsync(new Uri(new Uri(url), "api/host"));
            if (!answer.IsSuccessStatusCode) return false;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return false;
        }

        Console.WriteLine($"Positive Rate is already running at {url}");
        if (config.GetValue("Host:OpenBrowser", false)) OpenBrowser(url);
        return true;
    }

    public static void ShowFailure(Exception problem)
    {
        var portTaken = problem is IOException && problem.Message.Contains("address already in use", StringComparison.OrdinalIgnoreCase);
        Console.Error.WriteLine();
        Console.Error.WriteLine(portTaken
            ? "Positive Rate could not start: it is already running, or another program is using its port."
            : $"Positive Rate could not start: {problem.Message}");
        // A program started with no window to type into does not wait.
        if (Console.IsInputRedirected) return;
        Console.Error.WriteLine("Press Enter to close.");
        Console.ReadLine();
    }

    private static void OpenBrowser(string url)
    {
        try
        {
            Process.Start(OperatingSystem.IsWindows()
                ? new ProcessStartInfo(url) { UseShellExecute = true }
                : new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open", url));
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            Console.WriteLine($"Open {url} in your browser.");
        }
    }
}
