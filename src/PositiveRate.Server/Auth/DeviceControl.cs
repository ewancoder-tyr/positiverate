using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace PositiveRate.Server;

/// <summary>Who has the controls, as one device sees it: nobody, this device, or another one, named.</summary>
public sealed record ControlState(bool Held, bool Mine, string? HolderName);

/// <summary>
/// A student can open the school on several devices at once. Any of them can take the controls, and until it gives them back
/// it is the only one that can start an exercise, reposition the aircraft, or change anything else: the others only watch.
/// This guards against a stray tap on a tablet, not against an intruder. It is kept in memory, so restarting the school frees the controls.
/// </summary>
public sealed class DeviceControl
{
    private sealed record Holder(string DeviceId, string Name);

    private readonly ConcurrentDictionary<string, Holder> _holders = new();
    private int _version;

    /// <summary>Raised with each change, so the live stream knows to send the state again.</summary>
    public int Version => Volatile.Read(ref _version);

    public ControlState For(string userId, string deviceId) =>
        _holders.TryGetValue(userId, out var holder)
            ? new ControlState(true, holder.DeviceId == deviceId, holder.Name)
            : new ControlState(false, false, null);

    /// <summary>Whether this device may change something of this user's.</summary>
    public bool Allows(string userId, string deviceId) => For(userId, deviceId) is { Held: false } or { Mine: true };

    public void Take(string userId, string deviceId, string name)
    {
        _holders[userId] = new Holder(deviceId, name);
        Interlocked.Increment(ref _version);
    }

    public void Release(string userId)
    {
        if (_holders.TryRemove(userId, out _)) Interlocked.Increment(ref _version);
    }
}

/// <summary>Tells a student's devices apart, and keeps the ones without the controls from changing anything.</summary>
public static class Devices
{
    private const string Cookie = "positiverate-device";
    private const string Item = "positiverate.device";
    private static readonly TimeSpan CookieLife = TimeSpan.FromDays(3650);

    /// <summary>
    /// Gives each browser a lasting random id in a cookie, and refuses a request that changes something when another device has the controls.
    /// Taking and releasing the controls go through the same check, so only the holder can release them.
    /// </summary>
    public static void UseDevices(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var deviceId = context.Request.Cookies[Cookie];
        if (string.IsNullOrEmpty(deviceId))
        {
            deviceId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            context.Response.Cookies.Append(Cookie, deviceId, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, MaxAge = CookieLife, IsEssential = true });
        }

        context.Items[Item] = deviceId;

        var userId = context.RequestServices.GetRequiredService<ICurrentUser>().UserId;
        var control = context.RequestServices.GetRequiredService<DeviceControl>();
        if (SameOriginGuard.ChangesSomething(context.Request.Method) && !control.Allows(userId, deviceId))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ErrorResponse($"This device is read-only: the controls are with {control.For(userId, deviceId).HolderName}."));
            return;
        }

        await next(context);
    });

    public static string DeviceId(this HttpContext context) =>
        context.Items[Item] as string ?? throw new InvalidOperationException("UseDevices must run before the endpoints.");

    /// <summary>What to call a device on the others' screens, from what its browser says it is.</summary>
    public static string DeviceName(this HttpContext context)
    {
        var agent = context.Request.Headers.UserAgent.ToString();
        bool Has(string part) => agent.Contains(part, StringComparison.OrdinalIgnoreCase);

        if (Has("iPad")) return "an iPad";
        if (Has("iPhone")) return "an iPhone";
        if (Has("Android")) return Has("Mobile") ? "an Android phone" : "an Android tablet";
        if (Has("Windows")) return "a Windows computer";
        if (Has("Macintosh")) return "a Mac";
        if (Has("Linux")) return "a Linux computer";
        return "another device";
    }
}
