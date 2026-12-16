namespace Backend.Services.Email;

public class LoggingEmailService(ILogger<LoggingEmailService> logger) : IEmailService
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogWarning(
            "SMTP is not configured, email to {To} not sent: {Subject}\n{Text}",
            message.To,
            message.Subject,
            message.Text
        );
        return Task.CompletedTask;
    }
}
