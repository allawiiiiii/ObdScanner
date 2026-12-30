using System.Net;
using System.Net.Http.Json;

namespace ObdScanner.Api.Tests;

[Collection("Api")]
public class VehicleTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClientWithKey();

    [Fact]
    public async Task PostVehicle_ThenGet_ReturnsTheVehicle()
    {
        var registrationNumber = api.NextRegistrationNumber();

        var response = await _client.PostAsJsonAsync("/api/vehicles", Vehicle(registrationNumber));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<VehicleResponse>();
        Assert.Equal(new VehicleResponse(created!.Id, registrationNumber, "Volvo", "V70", 2012), created);

        var all = await _client.GetFromJsonAsync<List<VehicleResponse>>("/api/vehicles");
        Assert.Contains(created, all!);
    }

    [Fact]
    public async Task PostVehicle_SameRegistrationNumberWrittenDifferently_ReturnsConflict()
    {
        var registrationNumber = api.NextRegistrationNumber(); // for example QQQ001
        await _client.PostAsJsonAsync("/api/vehicles", Vehicle(registrationNumber));

        var withSpaceAndLowerCase = registrationNumber.Insert(3, " ").ToLowerInvariant(); // qqq 001
        var response = await _client.PostAsJsonAsync("/api/vehicles", Vehicle(withSpaceAndLowerCase));

        await response.AssertProblemAsync(HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "registrationNumber": "", "make": "Volvo", "model": "V70", "modelYear": 2012 }""")]
    [InlineData("""{ "registrationNumber": "QQQ-999", "make": "Volvo", "model": "V70", "modelYear": 2012 }""")]
    [InlineData("""{ "registrationNumber": "QQQ999", "make": "Volvo", "model": "V70" }""")]
    [InlineData("""{ "registrationNumber": "QQQ999", "make": "Volvo", "model": "V70", "modelYear": 1899 }""")]
    [InlineData("""{ not json""")]
    public async Task PostVehicle_InvalidValues_ReturnsBadRequest(string json)
    {
        var response = await _client.PostAsync("/api/vehicles", Json.Content(json));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
    }

    private static object Vehicle(string registrationNumber) =>
        new { registrationNumber, make = "Volvo", model = "V70", modelYear = 2012 };
}
