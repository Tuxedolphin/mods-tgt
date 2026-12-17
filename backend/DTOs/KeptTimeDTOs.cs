using System.ComponentModel.DataAnnotations;
using Backend.Models;

namespace Backend.DTOs;

public record KeptTimeResponse(
    Guid Id,
    KeptTimeKind Kind,
    string Label,
    WeekDay Day,
    int Start,
    int End
);

public record KeptTimeRequest : IValidatableObject
{
    [EnumDataType(typeof(KeptTimeKind))]
    public required KeptTimeKind Kind { get; init; }

    [Required, MaxLength(40)]
    public required string Label { get; init; }

    [EnumDataType(typeof(WeekDay))]
    public required WeekDay Day { get; init; }

    [Range(0, 1440)]
    public required int Start { get; init; }

    [Range(0, 1440)]
    public required int End { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Start >= End)
            yield return new ValidationResult("The start must be before the end.");
    }
}
