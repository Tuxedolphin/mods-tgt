namespace Backend.Services.Rooms;

public static partial class RoomServiceLogs
{
    [LoggerMessage(
        EventId = 3005,
        Level = LogLevel.Error,
        Message = "Failed to save changes for room {RoomId}; they stay pending and are retried on the next departure"
    )]
    public static partial void LogCommitFailed(ILogger logger, Exception exception, Guid roomId);
}
