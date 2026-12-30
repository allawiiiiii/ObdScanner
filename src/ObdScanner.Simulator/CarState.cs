namespace ObdScanner.Simulator;

/// <summary>The values of the simulated car at one moment.</summary>
public sealed record CarState(bool IgnitionOn, int Rpm, int Speed, int CoolantTemperature, double Voltage, ushort[] FaultCodes)
{
    private static readonly CarState Idling = new(
        IgnitionOn: true, Rpm: 820, Speed: 0, CoolantTemperature: 88, Voltage: 14.1, FaultCodes: []);

    /// <summary>
    /// Depends only on its arguments, so tests can ask for any point in time without waiting.
    /// </summary>
    public static CarState Get(Scenario scenario, TimeSpan elapsed) => scenario switch
    {
        Scenario.Driving => Drive(elapsed.TotalSeconds),
        Scenario.Fault => Idling with { FaultCodes = [0x0300, 0x0133] }, // P0300 and P0133
        Scenario.IgnitionOff => Idling with { IgnitionOn = false, Voltage = 12.4 },
        _ => Idling
    };

    private static CarState Drive(double seconds)
    {
        // Speed swings between 20 and 80 km/h, one full turn per minute.
        var speed = (int)Math.Round(50 + 30 * Math.Sin(seconds * 2 * Math.PI / 60));

        return Idling with
        {
            Speed = speed,
            Rpm = 800 + speed * 25,
            CoolantTemperature = (int)Math.Min(90, 20 + seconds / 2) // cold start, then steady at 90
        };
    }
}
