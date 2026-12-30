using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObdScanner.Api.Data;
using ObdScanner.Simulator;

namespace ObdScanner.Api.Tests;

/// <summary>Simulator over TCP -> Protocol -> API -> PostgreSQL.</summary>
[Collection("Api")]
public class FullChainTests(ApiFixture api)
{
    [Fact]
    public async Task FaultScenario_FaultCodesAndMeasurements_EndUpInTheDatabase()
    {
        var vehicleId = await api.CreateVehicleAsync();

        var response = await RunChainAsync(Scenario.Fault, vehicleId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await LoadFromDatabaseAsync(vehicleId);
        Assert.Equal(["P0300", "P0133"], saved.FaultCodes);
        Assert.Equal(30, saved.Measurements.Count);
        Assert.All(saved.Measurements, measurement =>
        {
            Assert.Equal(820, measurement.Rpm);
            Assert.Equal(0, measurement.Speed);
            Assert.Equal(88, measurement.CoolantTemperature);
            Assert.Equal(14.1, measurement.Voltage);
        });
    }

    private async Task<HttpResponseMessage> RunChainAsync(Scenario scenario, int vehicleId)
    {
        using var shutdown = new CancellationTokenSource();
        var simulator = new SimulatorServer(scenario, port: 0);
        var running = simulator.RunAsync(shutdown.Token);
        try
        {
            var session = await FakeEsp32.ReadSessionAsync(simulator.Port, vehicleId, count: 30, interval: TimeSpan.Zero);
            return await FakeEsp32.SendAsync(api.CreateClientWithKey(), session);
        }
        finally
        {
            await shutdown.CancelAsync();
            await running;
        }
    }

    // Reads the database directly, so that an error in the GET endpoints can not hide an error in saving.
    private async Task<Session> LoadFromDatabaseAsync(int vehicleId)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ObdDbContext>();
        return await db.Sessions.Include(session => session.Measurements).SingleAsync(session => session.VehicleId == vehicleId);
    }
}
