namespace Backend.Services.Email;

/// <summary>Delivers a single email. Called only by <see cref="EmailDispatcher"/>.</summary>
public interface IEmailService
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
