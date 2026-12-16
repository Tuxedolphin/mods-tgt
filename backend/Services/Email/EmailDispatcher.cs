namespace Backend.Services.Email;

/// <summary>Sends queued emails one at a time for the lifetime of the app.</summary>
public class EmailDispatcher(EmailQueue queue, IEmailService sender, ILogger<EmailDispatcher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await sender.SendAsync(message, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Failed to send email {Subject} to {To}", message.Subject, message.To);
            }
        }
    }
}
