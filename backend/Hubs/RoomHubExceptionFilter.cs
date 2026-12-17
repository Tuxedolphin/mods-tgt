using System.Collections;
using System.ComponentModel.DataAnnotations;
using Backend.DTOs;
using Backend.Exceptions;
using Microsoft.AspNetCore.SignalR;

namespace Backend.Hubs;

/// <summary>
/// Validates hub method arguments and turns expected errors into <see cref="HubException"/>s.
/// </summary>
/// <remarks>
/// SignalR skips the model validation MVC runs for controllers, so request DTOs are checked here
/// against their data annotations. Any exception other than a <see cref="HubException"/> reaches
/// the client as a generic "unexpected error", so not-found, forbidden and bad-request errors are
/// converted to keep their message.
/// </remarks>
public sealed class RoomHubExceptionFilter(ILogger<RoomHubExceptionFilter> logger) : IHubFilter
{
    private static readonly string DtoNamespace = typeof(CreateTimetableRequest).Namespace!;

    private readonly ILogger<RoomHubExceptionFilter> _logger = logger;

    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next
    )
    {
        foreach (var argument in invocationContext.HubMethodArguments)
            Validate(argument);

        try
        {
            return await next(invocationContext);
        }
        catch (Exception exception) when (ClientMessage(exception) is { } message)
        {
            RoomHubLogs.LogInvocationRejected(
                _logger,
                invocationContext.HubMethodName,
                exception.GetType().Name,
                message
            );
            throw new HubException(message);
        }
    }

    private static string? ClientMessage(Exception exception) =>
        exception switch
        {
            NotFoundException or ForbiddenException or BadRequestException or ConflictException =>
                exception.Message,
            _ => null,
        };

    private static void Validate(object? argument)
    {
        if (argument is IEnumerable<object> list)
        {
            foreach (var item in list)
                Validate(item);
            return;
        }

        if (argument is null || argument.GetType().Namespace != DtoNamespace)
            return;

        ValidateObject(argument);

        // Data annotations don't recurse, so validate items of collections (such as modules) too
        foreach (var property in argument.GetType().GetProperties())
        {
            if (property.PropertyType == typeof(string))
                continue;

            if (property.GetValue(argument) is IEnumerable items)
            {
                foreach (var item in items)
                {
                    if (item is not null)
                        ValidateObject(item);
                }
            }
        }
    }

    private static void ValidateObject(object value)
    {
        var results = new List<ValidationResult>();
        if (!Validator.TryValidateObject(value, new ValidationContext(value), results, true))
            throw new HubException(results[0].ErrorMessage);
    }
}
