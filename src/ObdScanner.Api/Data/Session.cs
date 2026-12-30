namespace ObdScanner.Api.Data;

/// <summary>One measuring session, uploaded all at once after the car has been read.</summary>
public class Session
{
    /// <summary>Created by the ESP32, so that it can safely send the same session again.</summary>
    public Guid Id { get; set; }

    public int VehicleId { get; set; }

    /// <summary>Set by the server, because the ESP32 has no reliable clock.</summary>
    public DateTimeOffset ReceivedAt { get; set; }

    public List<string> FaultCodes { get; set; } = [];
    public List<Measurement> Measurements { get; set; } = [];
}
