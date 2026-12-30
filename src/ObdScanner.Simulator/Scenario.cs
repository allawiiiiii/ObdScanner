namespace ObdScanner.Simulator;

public enum Scenario
{
    /// <summary>Engine idling, constant values.</summary>
    Idle,

    /// <summary>Values change over time.</summary>
    Driving,

    /// <summary>Idling with the fault codes P0300 and P0133.</summary>
    Fault,

    /// <summary>The adapter has power but the car does not answer.</summary>
    IgnitionOff,

    /// <summary>Idling, but replies are sometimes slow, cut off or missing.</summary>
    Flaky
}
