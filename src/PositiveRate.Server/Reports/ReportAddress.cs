using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// Where a problem report is sent, from configuration (<c>Reports:Address</c>). With none set, or one that can't be used, the school
/// sends nothing and a report is only a file. The scheme is https; plain http is taken only on this computer, so sending can be tried locally.
/// </summary>
public sealed class ReportAddress
{
    public ReportAddress(IConfiguration config) : this(config["Reports:Address"])
    {
    }

    public ReportAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return;
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var inbox) || inbox.UserInfo.Length > 0) return;
        if (inbox.Scheme != Uri.UriSchemeHttps && !(inbox.Scheme == Uri.UriSchemeHttp && inbox.IsLoopback)) return;

        Inbox = inbox;
    }

    /// <summary>Null when the school sends no reports.</summary>
    public Uri? Inbox { get; }
}
