namespace Backend.Models;

public enum KeptTimeKind
{
    Lunch,
    Study,
    Activity,
    DayOff,
    Other,
}

/// <summary>An hour the whole room wants free of classes. Classes may still overlap it; they are flagged.</summary>
public class KeptTime
{
    public const int MaxPerRoom = 30;

    public required Guid Id { get; set; }
    public required Guid RoomId { get; set; }
    public required KeptTimeKind Kind { get; set; }
    public required string Label { get; set; }
    public required WeekDay Day { get; set; }

    /// <summary>Minutes from midnight.</summary>
    public required int Start { get; set; }
    public required int End { get; set; }
}
