using System.Threading.Channels;

namespace Backend.Services.Email;

/// <summary>
/// Hands emails to a background sender so requests never wait on SMTP. Delivery is best effort:
/// messages are lost if the process stops before they are sent.
/// </summary>
public interface IEmailQueue
{
    void Enqueue(EmailMessage message);
}

public partial class EmailQueue(ILogger<EmailQueue> logger) : IEmailQueue
{
    private const int Capacity = 500;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
        },
        dropped => LogEmailDropped(logger, dropped.Subject, dropped.To)
    );

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public void Enqueue(EmailMessage message) => _channel.Writer.TryWrite(message);

    [LoggerMessage(
        EventId = 5001,
        Level = LogLevel.Warning,
        Message = "Email queue full, dropped {Subject} to {To}"
    )]
    private static partial void LogEmailDropped(ILogger logger, string subject, string to);
}
