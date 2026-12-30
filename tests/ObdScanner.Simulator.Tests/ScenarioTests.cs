using System.Globalization;
using ObdScanner.Protocol;

namespace ObdScanner.Simulator.Tests;

/// <summary>Reads the simulator over TCP and checks the replies with the Protocol project.</summary>
public class ScenarioTests
{
    [Fact]
    public async Task Idle_AllReadings_CanBeParsed()
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Idle);
        await simulator.SendAsync("ATE0");

        Assert.Equal(820, ObdParser.ParseRpm(await simulator.SendAsync("010C")).Value);
        Assert.Equal(0, ObdParser.ParseSpeed(await simulator.SendAsync("010D")).Value);
        Assert.Equal(88, ObdParser.ParseCoolantTemperature(await simulator.SendAsync("0105")).Value);
        Assert.Equal(14.1, ObdParser.ParseBatteryVoltage(await simulator.SendAsync("ATRV")).Value);
        Assert.Empty(ObdParser.ParseFaultCodes(await simulator.SendAsync("03")).Value);
    }

    [Fact]
    public async Task Fault_ReturnsBothFaultCodes()
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Fault);
        await simulator.SendAsync("ATE0");

        var result = ObdParser.ParseFaultCodes(await simulator.SendAsync("03"));

        Assert.Equal(["P0300", "P0133"], result.Value);
    }

    [Fact]
    public async Task IgnitionOff_CarDoesNotAnswer_ButAdapterDoes()
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.IgnitionOff);
        await simulator.SendAsync("ATE0");

        Assert.Equal(ObdStatus.UnableToConnect, ObdParser.ParseRpm(await simulator.SendAsync("010C")).Status);
        Assert.Equal(ObdStatus.UnableToConnect, ObdParser.ParseFaultCodes(await simulator.SendAsync("03")).Status);
        Assert.Equal(12.4, ObdParser.ParseBatteryVoltage(await simulator.SendAsync("ATRV")).Value);
    }

    [Fact]
    public async Task Driving_SpeedChangesWhileConnected()
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Driving);
        await simulator.SendAsync("ATE0");
        var firstSpeed = ObdParser.ParseSpeed(await simulator.SendAsync("010D")).Value;

        // Asks until the value changes instead of sleeping for a fixed time.
        var speed = firstSpeed;
        for (var attempt = 0; attempt < 100 && speed == firstSpeed; attempt++)
        {
            await Task.Delay(50);
            speed = ObdParser.ParseSpeed(await simulator.SendAsync("010D")).Value;
        }

        Assert.NotEqual(firstSpeed, speed);
    }

    [Theory]
    [InlineData(0, 50, 2050, 20)]
    [InlineData(15, 80, 2800, 27)]
    [InlineData(45, 20, 1300, 42)]
    [InlineData(600, 50, 2050, 90)]
    public void Driving_AtGivenTime_HasExpectedValues(int seconds, int speed, int rpm, int coolant)
    {
        var car = CarState.Get(Scenario.Driving, TimeSpan.FromSeconds(seconds));

        Assert.Equal(speed, car.Speed);
        Assert.Equal(rpm, car.Rpm);
        Assert.Equal(coolant, car.CoolantTemperature);
    }

    [Fact]
    public async Task BatteryVoltage_OnSwedishComputer_StillUsesDecimalPoint()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            // Set before the simulator starts, because the server task inherits the culture.
            CultureInfo.CurrentCulture = new CultureInfo("sv-SE");
            await using var simulator = await SimulatorConnection.StartAsync(Scenario.Idle);
            await simulator.SendAsync("ATE0");

            Assert.Equal("14.1V\r\r>", await simulator.SendAsync("ATRV"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
