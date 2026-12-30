namespace ObdScanner.Simulator.Tests;

/// <summary>Checks the exact text that is sent, including echo, spaces and line endings.</summary>
public class CommandTests
{
    [Theory]
    [InlineData("ATZ", "ELM327 v1.5")]
    [InlineData("ATD", "OK")]
    [InlineData("ATE0", "OK")]
    [InlineData("ATE1", "OK")]
    [InlineData("ATL0", "OK")]
    [InlineData("ATL1", "OK")]
    [InlineData("ATS0", "OK")]
    [InlineData("ATS1", "OK")]
    [InlineData("ATH0", "OK")]
    [InlineData("ATH1", "OK")]
    [InlineData("ATSP0", "OK")]
    [InlineData("0100", "41 00 BE 3E A8 13")]
    [InlineData("01 0d", "41 0D 00")] // spaces and lower case are ignored
    [InlineData("ATXX", "?")]
    [InlineData("0199", "?")]
    [InlineData("hello", "?")]
    public async Task Command_ReturnsExpectedReply(string command, string expected)
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Idle);
        await simulator.SendAsync("ATE0");

        Assert.Equal(expected + "\r\r>", await simulator.SendAsync(command));
    }

    [Fact]
    public async Task Echo_IsOnFromStart_AndCanBeTurnedOffAndOn()
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Idle);

        Assert.Equal("010D\r41 0D 00\r\r>", await simulator.SendAsync("010D"));

        await simulator.SendAsync("ATE0");
        Assert.Equal("41 0D 00\r\r>", await simulator.SendAsync("010D"));

        await simulator.SendAsync("ATE1");
        Assert.Equal("010D\r41 0D 00\r\r>", await simulator.SendAsync("010D"));
    }

    [Theory]
    [InlineData("ATZ")]
    [InlineData("ATD")]
    public async Task Reset_TurnsEchoAndSpacesBackOn(string resetCommand)
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Idle);
        await simulator.SendAsync("ATE0");
        await simulator.SendAsync("ATS0");

        await simulator.SendAsync(resetCommand);

        Assert.Equal("010D\r41 0D 00\r\r>", await simulator.SendAsync("010D"));
    }

    [Fact]
    public async Task Command_SplitOverSeveralPackets_IsAnsweredOnce()
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Idle);
        await simulator.SendAsync("ATE0");

        await simulator.WriteAsync("01");
        await Task.Delay(50); // gives the first part time to arrive on its own
        await simulator.WriteAsync("0D");
        await Task.Delay(50);
        await simulator.WriteAsync("\r");

        Assert.Equal("41 0D 00\r\r>", await simulator.ReadReplyAsync());
    }

    [Fact]
    public async Task TwoCommands_InOnePacket_AreBothAnsweredInOrder()
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Idle);
        await simulator.SendAsync("ATE0");

        await simulator.WriteAsync("010D\r0105\r");

        Assert.Equal("41 0D 00\r\r>", await simulator.ReadReplyAsync());
        Assert.Equal("41 05 80\r\r>", await simulator.ReadReplyAsync());
    }

    [Fact]
    public async Task Reconnect_StartsWithDefaultSettings()
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Idle);
        await simulator.SendAsync("ATE0");

        await simulator.ReconnectAsync();

        Assert.Equal("010D\r41 0D 00\r\r>", await simulator.SendAsync("010D"));
    }
}
