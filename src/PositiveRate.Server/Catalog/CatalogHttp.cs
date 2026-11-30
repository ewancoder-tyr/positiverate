using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;

namespace PositiveRate.Server;

/// <summary>
/// The school's only requests to the internet: the catalog's index, and one archive at a time.
/// Each has a time limit and a size limit, and no redirect is followed: the catalog is static files at one address, and an answer that
/// sends the school elsewhere is refused. A fault comes back as a <see cref="CatalogException"/> with a sentence for the student.
/// </summary>
public sealed class CatalogHttp(IHttpClientFactory clients)
{
    public const string ClientName = "catalog";

    /// <summary>One published version is about 600 bytes of it.</summary>
    public const int MaxIndexBytes = 4 * 1024 * 1024;

    /// <summary>Connecting included. The page waits for it, so it is short.</summary>
    public static readonly TimeSpan IndexTime = TimeSpan.FromSeconds(10);

    /// <summary>How long a download may send nothing before it is given up.</summary>
    public static readonly TimeSpan StallTime = TimeSpan.FromSeconds(30);

    /// <summary>For the whole download: enough for the largest archive a school takes, on a slow line.</summary>
    public static readonly TimeSpan DownloadTime = TimeSpan.FromMinutes(30);

    /// <summary>The client's own timeout is off: each request is timed by this class.</summary>
    public static void Register(IServiceCollection services) =>
        services.AddHttpClient(ClientName, client =>
            {
                client.Timeout = Timeout.InfiniteTimeSpan;
                client.DefaultRequestHeaders.UserAgent.ParseAdd("PositiveRate");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = IndexTime });

    /// <exception cref="CatalogException">The catalog did not answer, answered with something else, or its index can't be used.</exception>
    public async Task<CatalogIndex> IndexAsync(Uri index, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(IndexTime);
        using var json = new MemoryStream();
        await AskAsync(index, async response =>
        {
            await using var body = await response.Content.ReadAsStreamAsync(limit.Token);
            var buffer = new byte[81920];
            int read;
            while ((read = await body.ReadAsync(buffer, limit.Token)) > 0)
            {
                if (json.Length + read > MaxIndexBytes) throw new CatalogException("The catalog's list is too large to be read.");
                json.Write(buffer, 0, read);
            }
        }, limit.Token, ct);

        json.Position = 0;
        try
        {
            return CatalogIndex.Read(json);
        }
        catch (InvalidDataException e)
        {
            throw new CatalogException(e.Message);
        }
    }

    /// <param name="size">The size the index gives the archive. An answer of any other size is refused.</param>
    /// <exception cref="CatalogException">The catalog did not send the archive it listed.</exception>
    public async Task DownloadAsync(Uri archive, long size, Stream to, CancellationToken ct)
    {
        using var whole = CancellationTokenSource.CreateLinkedTokenSource(ct);
        whole.CancelAfter(DownloadTime);
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(whole.Token);
        stall.CancelAfter(StallTime);
        await AskAsync(archive, async response =>
        {
            const string otherSize = "The downloaded file is not the size the catalog lists. Nothing was installed.";
            if (response.Content.Headers.ContentLength is { } length && length != size) throw new CatalogException(otherSize);

            await using var body = await response.Content.ReadAsStreamAsync(stall.Token);
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = await body.ReadAsync(buffer, stall.Token)) > 0)
            {
                total += read;
                if (total > size) throw new CatalogException(otherSize);
                await to.WriteAsync(buffer.AsMemory(0, read), stall.Token);
                stall.CancelAfter(StallTime);
            }

            if (total != size) throw new CatalogException("The download ended before the whole course had arrived. Nothing was installed. Try again.");
        }, stall.Token, ct);
    }

    /// <summary>Turns every fault of a request into a <see cref="CatalogException"/> with a sentence for the student.</summary>
    /// <param name="limited">Cancelled when the request has taken too long, or when the caller gave up.</param>
    /// <param name="caller">Cancelled only when the caller gave up, which is not the catalog's fault.</param>
    private async Task AskAsync(Uri address, Func<HttpResponseMessage, Task> take, CancellationToken limited, CancellationToken caller)
    {
        try
        {
            using var client = clients.CreateClient(ClientName);
            using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, limited);
            if ((int)response.StatusCode is >= 300 and < 400) throw new CatalogException("The catalog redirected to another address, which the school does not follow.");
            if (!response.IsSuccessStatusCode) throw new CatalogException($"The catalog answered with an error ({(int)response.StatusCode}).");
            await take(response);
        }
        catch (OperationCanceledException) when (!caller.IsCancellationRequested)
        {
            throw new CatalogException("The catalog did not answer in time.");
        }
        catch (HttpRequestException e)
        {
            throw new CatalogException(e.HttpRequestError switch
            {
                HttpRequestError.NameResolutionError => "The catalog's address was not found. Is this computer online?",
                HttpRequestError.ConnectionError => "The catalog did not accept the connection.",
                HttpRequestError.SecureConnectionError => "A secure connection to the catalog could not be made.",
                _ => $"The catalog can't be reached: {e.Message}",
            });
        }
        catch (IOException e)
        {
            throw new CatalogException($"The connection to the catalog was lost: {e.Message}");
        }
    }
}
