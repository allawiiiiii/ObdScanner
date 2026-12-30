namespace ObdScanner.Api.Data;

/// <summary>One reading. A null value means that the car gave no usable answer.</summary>
public class Measurement
{
    public Guid SessionId { get; set; }
    public int SequenceNumber { get; set; }

    /// <summary>Milliseconds since the session started.</summary>
    public int ElapsedMs { get; set; }

    public double? Rpm { get; set; }
    public int? Speed { get; set; }
    public int? CoolantTemperature { get; set; }
    public double? Voltage { get; set; }
}
