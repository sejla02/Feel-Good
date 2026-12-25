using FeelGood.Application;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FeelGood.API;

/// <summary>Turns exceptions into answers. Details of unexpected errors go only to the log.</summary>
public sealed class ApiErrors(ILogger<ApiErrors> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var status = exception switch
        {
            InvalidInputException => StatusCodes.Status400BadRequest,
            NotFoundException => StatusCodes.Status404NotFound,
            BusinessException => StatusCodes.Status409Conflict,
            FileTooLargeException => StatusCodes.Status413PayloadTooLarge,
            TooManyAttemptsException => StatusCodes.Status429TooManyRequests,
            ServiceUnavailableException => StatusCodes.Status503ServiceUnavailable,
            BadHttpRequestException bad => bad.StatusCode,
            _ => StatusCodes.Status500InternalServerError
        };
        if (status == StatusCodes.Status500InternalServerError)
            log.LogError(exception, "{Method} {Path} failed. Trace {Trace}.", context.Request.Method, context.Request.Path, context.TraceIdentifier);
        if (exception is TooManyAttemptsException limited)
            context.Response.Headers.RetryAfter = ((int)Math.Ceiling(limited.Wait.TotalSeconds)).ToString();

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Detail = exception switch
            {
                UserException => exception.Message,
                BadHttpRequestException => "Zahtjev nije ispravan.",
                _ => "Došlo je do greške na serveru. Pokušajte ponovo."
            }
        }, options: null, contentType: "application/problem+json", ct);
        return true;
    }
}
