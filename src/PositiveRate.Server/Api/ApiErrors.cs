using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace PositiveRate.Server;

/// <summary>A request that can't be carried out, with a message written for the student.</summary>
public abstract class ApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>The request is fine, but the school isn't in a state to do it: nothing is connected, or a recording is already running.</summary>
public sealed class ConflictException(string message) : ApiException(StatusCodes.Status409Conflict, message);

public sealed class InvalidRequestException(string message) : ApiException(StatusCodes.Status400BadRequest, message);

/// <summary>The course catalog, another machine, did not give what the school asked it for. Nothing is wrong with the school or the request.</summary>
public sealed class CatalogException(string message) : ApiException(StatusCodes.Status502BadGateway, message);

public sealed class NotFoundException() : ApiException(StatusCodes.Status404NotFound, "Not found.");

public sealed record ErrorResponse(string Error);

public static class ApiErrors
{
    /// <summary>Turns an <see cref="ApiException"/> thrown anywhere in a request into its status code and a JSON error the web app shows as it is.</summary>
    public static void UseApiErrors(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        try
        {
            await next(context);
        }
        catch (ApiException e) when (!context.Response.HasStarted)
        {
            context.Response.StatusCode = e.StatusCode;
            await context.Response.WriteAsJsonAsync(new ErrorResponse(e.Message));
        }
    });
}
