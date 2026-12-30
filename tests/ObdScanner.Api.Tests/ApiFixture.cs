using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ObdScanner.Api.Data;
using Testcontainers.PostgreSql;

namespace ObdScanner.Api.Tests;

/// <summary>
/// Starts a real PostgreSQL in Docker and the API in memory, once for all tests.
/// The tests never clean the database. Instead each test creates its own vehicle.
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestApiKey = "key-for-tests-only";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private int _vehicleCount;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // The same migrations as in the real database, so they are tested too.
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ObdDbContext>().Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Database", _postgres.GetConnectionString());
        builder.UseSetting("ApiKey", TestApiKey);
    }

    public HttpClient CreateClientWithKey()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(ApiKey.HeaderName, TestApiKey);
        return client;
    }

    /// <summary>The letter Q is never used on Swedish plates, so QQQ001 can not be a real car.</summary>
    public string NextRegistrationNumber() => $"QQQ{Interlocked.Increment(ref _vehicleCount):000}";

    public async Task<int> CreateVehicleAsync()
    {
        var response = await CreateClientWithKey().PostAsJsonAsync("/api/vehicles", new
        {
            registrationNumber = NextRegistrationNumber(), make = "Volvo", model = "V70", modelYear = 2012
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<VehicleResponse>())!.Id;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

// Test classes marked [Collection("Api")] share one ApiFixture.
[CollectionDefinition("Api")]
public class ApiCollection : ICollectionFixture<ApiFixture>;
