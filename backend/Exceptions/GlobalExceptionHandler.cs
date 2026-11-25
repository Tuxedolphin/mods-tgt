using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Exceptions;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        var (statusCode, message, errorCode) = exception switch
        {
            BadRequestException ex => (400, ex.Message, (string?)null),
            AuthException ex => (ex.StatusCode, ex.Message, ex.ErrorCode),
            UnauthorizedAccessException ex => (401, ex.Message, null),
            NotFoundException ex => (404, ex.Message, null),
            ForbiddenException ex => (403, ex.Message, null),
            ConflictException ex => (409, ex.Message, null),
            ExternalServiceException ex => (502, ex.Message, null),
            _ => (500, "An unexpected error occurred.", null),
        };

        if (statusCode >= 500)
            _logger.LogError(exception, "Unhandled exception occurred: {Message}", exception.Message);
        else
            _logger.LogInformation("Request failed with {StatusCode}: {Message}", statusCode, message);

        context.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = message,
            Type = exception.GetType().Name,
        };

        if (errorCode != null)
        {
            problemDetails.Extensions["errorCode"] = errorCode;
        }

        await context.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true;
    }
}
