using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace PositiveRate.Server;

public static class ReportEndpoints
{
    public static void MapReports(this IEndpointRouteBuilder api)
    {
        api.MapGet("/reports", (ProblemReports reports, ICurrentUser user) => reports.Choices(user.UserId));
        api.MapPost("/reports", (ProblemReportRequest request, ProblemReports reports, ICurrentUser user) =>
        {
            var file = reports.Write(user.UserId, request);
            return Results.File(file.Archive, "application/zip", file.FileName);
        });
        api.MapPost("/reports/send", (ProblemReportRequest request, ProblemReports reports, ICurrentUser user, CancellationToken ct) => reports.SendAsync(user.UserId, request, ct));
    }
}
