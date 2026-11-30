using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;

namespace PositiveRate.Server;

public static class CourseInstallEndpoints
{
    public static void MapCourseInstall(this IEndpointRouteBuilder api)
    {
        // The body is the archive. sha256, when given, is what it must hash to. Without replace, a course that is already there is left as it is and the answer says so.
        api.MapPost("/courses", async (HttpContext context, string? sha256, bool? replace, CourseInstaller installer, CancellationToken ct) =>
        {
            if (context.Request.ContentLength > CourseArchive.MaxArchiveBytes) throw new InvalidRequestException($"The file is larger than {CourseArchive.MaxArchiveBytes / (1024 * 1024)} MB, the most a course may be.");
            // A course with its audio is larger than a request may usually be. The installer stops reading at the archive's own limit.
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = CourseArchive.MaxArchiveBytes + 1;
            return await installer.InstallAsync(context.Request.Body, sha256, replace == true, ct);
        });
        api.MapPost("/courses/rescan", (CourseInstaller installer) =>
        {
            installer.Rescan();
            return Results.NoContent();
        });
        // place names the copy when both course folders hold the course.
        api.MapGet("/courses/{courseId}/archive", (string courseId, string? place, CourseExporter exporter) =>
        {
            var exported = exporter.Export(courseId, place);
            return Results.File(exported.Archive, "application/zip", exported.FileName);
        });
        api.MapDelete("/courses/{courseId}", (string courseId, string? place, CourseInstaller installer) =>
        {
            installer.Remove(courseId, place);
            return Results.NoContent();
        });
        // Shows again a course that was removed from a read-only folder.
        api.MapPost("/courses/{courseId}/show", (string courseId, CourseInstaller installer) =>
        {
            installer.Show(courseId);
            return Results.NoContent();
        });
    }
}
