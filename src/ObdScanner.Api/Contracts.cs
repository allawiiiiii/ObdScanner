using System.ComponentModel.DataAnnotations;

namespace ObdScanner.Api;

// The JSON that goes in and out of the API. Kept apart from the database classes,
// so that a client can never set for example ReceivedAt.
//
// Required values are nullable on purpose: a missing number would otherwise
// silently become 0 instead of giving a validation error.

public record CreateVehicleRequest
{
    [Required, RegularExpression("^[A-Za-zÅÄÖåäö0-9 ]{2,10}$")]
    public string? RegistrationNumber { get; init; }

    [Required, StringLength(50)]
    public string? Make { get; init; }

    [Required, StringLength(50)]
    public string? Model { get; init; }

    [Required, Range(1900, 2100)]
    public int? ModelYear { get; init; }
}

public record CreateSessionRequest : IValidatableObject
{
    public const int MaxMeasurements = 5000;

    [Required]
    public Guid? SessionId { get; init; }

    [Required]
    public int? VehicleId { get; init; }

    [Required, MaxLength(100)]
    public List<string>? FaultCodes { get; init; }

    [Required, MaxLength(MaxMeasurements)]
    public List<MeasurementRequest>? Measurements { get; init; }

    // Rules that attributes can not express.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // An ESP32 bug that always sends zeros would make every session look like a duplicate.
        if (SessionId == Guid.Empty)
            yield return new ValidationResult("SessionId must not be all zeros.", [nameof(SessionId)]);

        if (FaultCodes!.Any(code => !IsFaultCode(code)))
            yield return new ValidationResult("Fault codes must look like P0300.", [nameof(FaultCodes)]);

        if (Measurements!.Any(measurement => measurement is null))
            yield return new ValidationResult("Measurements must not contain null.", [nameof(Measurements)]);
        else if (Measurements!.DistinctBy(measurement => measurement.SequenceNumber).Count() != Measurements!.Count)
            yield return new ValidationResult("Sequence numbers must be unique.", [nameof(Measurements)]);
    }

    // One letter, one digit 0-3, then three hex digits.
    private static bool IsFaultCode(string? code) =>
        code is { Length: 5 }
        && "PCBU".Contains(code[0])
        && code[1] is >= '0' and <= '3'
        && code[2..].All(char.IsAsciiHexDigitUpper);
}

public record MeasurementRequest
{
    [Required, Range(0, int.MaxValue)]
    public int? SequenceNumber { get; init; }

    [Required, Range(0, 24 * 60 * 60 * 1000)] // at most 24 hours
    public int? ElapsedMs { get; init; }

    // 0.0 and not 0: with whole numbers, Range rounds the value before it compares.
    [Range(0.0, 10000.0)]
    public double? Rpm { get; init; }

    [Range(0, 255)] // one byte in the OBD reply
    public int? Speed { get; init; }

    [Range(-40, 215)] // one byte minus 40
    public int? CoolantTemperature { get; init; }

    [Range(0.0, 30.0)] // trucks have 24 V systems
    public double? Voltage { get; init; }
}

public record VehicleResponse(int Id, string RegistrationNumber, string Make, string Model, int ModelYear);

public record SessionSummaryResponse(
    Guid SessionId, int VehicleId, DateTimeOffset ReceivedAt, List<string> FaultCodes, int MeasurementCount);

public record SessionResponse(
    Guid SessionId, int VehicleId, DateTimeOffset ReceivedAt, List<string> FaultCodes, List<MeasurementResponse> Measurements);

public record MeasurementResponse(
    int SequenceNumber, int ElapsedMs, double? Rpm, int? Speed, int? CoolantTemperature, double? Voltage);
