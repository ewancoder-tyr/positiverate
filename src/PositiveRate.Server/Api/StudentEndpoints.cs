using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

public static class StudentEndpoints
{
    public static void MapStudent(this IEndpointRouteBuilder api)
    {
        api.MapGet("/student", (StudentService student, ICurrentUser user) => student.Get(user.UserId));
        api.MapPut("/student/preferences", (StudentPreferences preferences, StudentService student, ICurrentUser user) =>
            student.SavePreferences(user.UserId, preferences));

        // A device that may not take or release the controls never gets this far: see Devices.
        api.MapPost("/control/take", (HttpContext context, DeviceControl control, ICurrentUser user) =>
        {
            control.Take(user.UserId, context.DeviceId(), context.DeviceName());
            return Results.NoContent();
        });
        api.MapPost("/control/release", (DeviceControl control, ICurrentUser user) =>
        {
            control.Release(user.UserId);
            return Results.NoContent();
        });

        api.MapGet("/devices", (HttpContext context, IConfiguration config) =>
        {
            var open = NetworkHosts.OpenToNetwork(config["Urls"]);
            return new DevicesResponse(open, open ? [.. NetworkHosts.Addresses().Select(address => $"{context.Request.Scheme}://{address}:{context.Connection.LocalPort}")] : []);
        });
    }
}
