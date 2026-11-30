using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace PositiveRate.Server;

/// <summary>The report could not be sent. Nothing is wrong with the report: it can still be saved as a file.</summary>
public sealed class ReportNotSentException(string message) : ApiException(StatusCodes.Status502BadGateway, message + " You can still save the report as a file.");

/// <summary>
/// Sends one report to <see cref="ReportAddress"/>, and only when the student pressed for it. The request has a time limit and follows no
/// redirect, so a report goes to the address in the settings or nowhere. A fault comes back with a sentence for the student.
/// </summary>
public sealed class ReportSender(IHttpClientFactory clients, ReportAddress address)
{
    public const string ClientName = "reports";

    /// <summary>For the whole upload, on a slow line.</summary>
    public static readonly TimeSpan SendTime = TimeSpan.FromMinutes(10);

    public static void Register(IServiceCollection services) =>
        services.AddHttpClient(ClientName, client =>
            {
                client.Timeout = Timeout.InfiniteTimeSpan;
                client.DefaultRequestHeaders.UserAgent.ParseAdd("PositiveRate");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(10) });

    /// <returns>The name the report was kept under.</returns>
    /// <exception cref="ReportNotSentException">It was not taken, with why.</exception>
    public async Task<string> SendAsync(Stream report, CancellationToken ct)
    {
        var inbox = address.Inbox ?? throw new ReportNotSentException("This school is not set up to send reports.");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(SendTime);
        try
        {
            using var client = clients.CreateClient(ClientName);
            using var content = new StreamContent(report);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            content.Headers.ContentLength = report.Length - report.Position;
            using var response = await client.PostAsync(inbox, content, limit.Token);
            if (!response.IsSuccessStatusCode) throw new ReportNotSentException(Refusal(response.StatusCode));

            return (await response.Content.ReadFromJsonAsync<Kept>(limit.Token))?.Id ?? throw new ReportNotSentException("The report was sent, but the answer could not be read.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ReportNotSentException("Sending the report took too long.");
        }
        catch (HttpRequestException e)
        {
            throw new ReportNotSentException(e.HttpRequestError == HttpRequestError.NameResolutionError
                ? "The address reports go to was not found. Is this computer online?"
                : $"The report could not be sent: {e.Message}");
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException)
        {
            throw new ReportNotSentException($"The report could not be sent: {e.Message}");
        }
    }

    private static string Refusal(HttpStatusCode status) => status switch
    {
        HttpStatusCode.RequestEntityTooLarge => "This report is too large to send. A shorter recording may go through.",
        HttpStatusCode.TooManyRequests => "Too many reports came from your address in the last hour. Try again later.",
        HttpStatusCode.ServiceUnavailable => "No more reports can be taken right now.",
        _ => $"The report was not taken ({(int)status}).",
    };

    private sealed record Kept(string Id);
}
