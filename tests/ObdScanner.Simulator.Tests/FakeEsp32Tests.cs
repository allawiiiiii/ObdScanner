namespace ObdScanner.Simulator.Tests;

public class FakeEsp32Tests
{
    [Fact]
    public async Task Flaky_SomeValuesAreMissing_ButNoneAreWrong()
    {
        var session = await ReadAsync(Scenario.Flaky, seed: 42);

        Assert.Equal(Enumerable.Range(1, 30), session.Measurements.Select(reading => reading.SequenceNumber));
        Assert.Contains(session.Measurements, reading => reading.Rpm is null);
        Assert.Contains(session.Measurements, reading => reading.Rpm is not null);
        Assert.All(session.Measurements, reading =>
        {
            Assert.True(reading.Rpm is null or 820);
            Assert.True(reading.Speed is null or 0);
            Assert.True(reading.CoolantTemperature is null or 88);
            Assert.True(reading.Voltage is null or 14.1);
        });
    }

    [Fact]
    public async Task IgnitionOff_FailsInsteadOfReportingNoFaultCodes()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(Scenario.IgnitionOff));

        Assert.Contains("UnableToConnect", error.Message);
    }

    private static async Task<SessionUpload> ReadAsync(Scenario scenario, int seed = 1)
    {
        using var shutdown = new CancellationTokenSource();
        var simulator = new SimulatorServer(scenario, port: 0, seed, slowDelay: TimeSpan.Zero);
        var running = simulator.RunAsync(shutdown.Token);
        try
        {
            return await FakeEsp32.ReadSessionAsync(simulator.Port, vehicleId: 1, count: 30, interval: TimeSpan.Zero);
        }
        finally
        {
            await shutdown.CancelAsync();
            await running;
        }
    }
}
