using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// The school is open to every device on the student's network, so a phone or tablet can follow a flight.
/// It answers to an address, to "localhost", and to this computer's name, and to no other name:
/// a web site elsewhere can point its own name at this computer, and its pages would then count as the school's.
/// More names, for a server reached by a domain name, go in Server:HostNames, where "*" allows any.
/// </summary>
public static class NetworkHosts
{
    public static void UseNetworkHosts(this IApplicationBuilder app, IConfiguration config)
    {
        var extra = config.GetSection("Server:HostNames").Get<string[]>() ?? [];
        var names = new HashSet<string>(extra, StringComparer.OrdinalIgnoreCase) { "localhost", Environment.MachineName, Environment.MachineName + ".local" };
        var any = names.Contains("*");

        app.Use(async (context, next) =>
        {
            var host = context.Request.Host.Host;
            if (!any && !names.Contains(host) && !IPAddress.TryParse(host.Trim('[', ']'), out _))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new ErrorResponse(
                    $"The school doesn't answer to the name '{host}'. Open it by this computer's address, or add the name to Server:HostNames in appsettings.json."));
                return;
            }

            await next(context);
        });
    }

    /// <summary>The addresses other devices on the network can reach this computer by: those of the connections that lead somewhere.</summary>
    public static IReadOnlyList<string> Addresses()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(n => n.GetIPProperties())
                .Where(p => p.GatewayAddresses.Count > 0)
                .SelectMany(p => p.UnicastAddresses)
                .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                .Select(a => a.Address.ToString())
                .Distinct()
                .ToList();
        }
        catch (NetworkInformationException)
        {
            return [];
        }
    }
}
