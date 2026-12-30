using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace ObdScanner.Api.Tests;

[Collection("Api")]
public class SessionTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClientWithKey();

    [Fact]
    public async Task PostSession_ThenGet_ReturnsEverythingThatWasSent()
    {
        var vehicleId = await api.CreateVehicleAsync();
        var sessionId = Guid.NewGuid();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        // Sent in the wrong order and with missing values, both of which can happen.
        var response = await _client.PostAsync("/api/sessions", Json.Content($$"""
            {
              "sessionId": "{{sessionId}}",
              "vehicleId": {{vehicleId}},
              "faultCodes": ["P0300", "P0133"],
              "measurements": [
                { "sequenceNumber": 2, "elapsedMs": 1000, "speed": null },
                { "sequenceNumber": 1, "elapsedMs": 0, "rpm": 820.25, "speed": 0, "coolantTemperature": -5, "voltage": 14.1 }
              ]
            }
            """));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/sessions/{sessionId}", response.Headers.Location?.ToString());

        var session = await _client.GetFromJsonAsync<SessionResponse>($"/api/sessions/{sessionId}");
        Assert.Equal(vehicleId, session!.VehicleId);
        Assert.Equal(["P0300", "P0133"], session.FaultCodes);
        Assert.InRange(session.ReceivedAt, before, DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.Equal(
            [
                new MeasurementResponse(1, 0, 820.25, 0, -5, 14.1),
                new MeasurementResponse(2, 1000, null, null, null, null)
            ],
            session.Measurements);
    }

    [Fact]
    public async Task PostSession_SameSessionTwice_IsSavedOnce()
    {
        var vehicleId = await api.CreateVehicleAsync();
        var session = ValidSession(vehicleId);

        var first = await PostAsync(session);
        var second = await PostAsync(session);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        // Same answer both times, including the time it was received.
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());

        var saved = Assert.Single(await GetSessionsAsync(vehicleId));
        Assert.Equal(1, saved.MeasurementCount);
    }

    [Fact]
    public async Task PostSession_SameSessionAtTheSameTime_IsSavedOnce()
    {
        var vehicleId = await api.CreateVehicleAsync();

        // Several rounds, because two requests do not collide every time.
        for (var round = 1; round <= 20; round++)
        {
            var session = ValidSession(vehicleId);

            var responses = await Task.WhenAll(PostAsync(session), PostAsync(session));

            Assert.Equal(
                [HttpStatusCode.OK, HttpStatusCode.Created],
                responses.Select(response => response.StatusCode).Order());
            Assert.Equal(round, (await GetSessionsAsync(vehicleId)).Count);
        }
    }

    [Theory]
    [InlineData("rpm", -1)]
    [InlineData("rpm", 10000.25)]
    [InlineData("speed", -1)]
    [InlineData("speed", 256)]
    [InlineData("coolantTemperature", -41)]
    [InlineData("coolantTemperature", 216)]
    [InlineData("voltage", -0.1)]
    [InlineData("voltage", 30.1)]
    [InlineData("elapsedMs", -1)]
    [InlineData("elapsedMs", 86_400_001)]
    [InlineData("elapsedMs", null)]
    [InlineData("sequenceNumber", -1)]
    [InlineData("sequenceNumber", null)]
    [InlineData("speed", "fast")]
    public async Task PostSession_InvalidMeasurement_ReturnsBadRequestAndSavesNothing(string field, object? value)
    {
        var vehicleId = await api.CreateVehicleAsync();
        var session = ValidSession(vehicleId);
        session["measurements"]![0]![field] = JsonValue.Create(value);

        var response = await PostAsync(session);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
        Assert.Empty(await GetSessionsAsync(vehicleId));
    }

    [Theory]
    [InlineData("sessionId", null)]
    [InlineData("sessionId", "\"00000000-0000-0000-0000-000000000000\"")]
    [InlineData("sessionId", "\"not a guid\"")]
    [InlineData("vehicleId", null)]
    [InlineData("faultCodes", null)]
    [InlineData("faultCodes", "[null]")]
    [InlineData("faultCodes", "[\"X0300\"]")]
    [InlineData("faultCodes", "[\"P4300\"]")]
    [InlineData("faultCodes", "[\"P030\"]")]
    [InlineData("measurements", null)]
    [InlineData("measurements", "[null]")]
    [InlineData("measurements", """[{ "sequenceNumber": 1, "elapsedMs": 0 }, { "sequenceNumber": 1, "elapsedMs": 5 }]""")]
    public async Task PostSession_InvalidField_ReturnsBadRequest(string field, string? json)
    {
        var session = ValidSession(await api.CreateVehicleAsync());
        session[field] = json is null ? null : JsonNode.Parse(json);

        var response = await PostAsync(session);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(CreateSessionRequest.MaxMeasurements, HttpStatusCode.Created)]
    [InlineData(CreateSessionRequest.MaxMeasurements + 1, HttpStatusCode.BadRequest)]
    public async Task PostSession_NumberOfMeasurements_IsLimited(int count, HttpStatusCode expected)
    {
        var session = ValidSession(await api.CreateVehicleAsync());
        session["measurements"] = new JsonArray(Enumerable.Range(1, count)
            .Select(number => (JsonNode)new JsonObject { ["sequenceNumber"] = number, ["elapsedMs"] = number * 1000 })
            .ToArray());

        Assert.Equal(expected, (await PostAsync(session)).StatusCode);
    }

    [Fact]
    public async Task PostSession_UnknownVehicle_ReturnsBadRequest()
    {
        var response = await PostAsync(ValidSession(vehicleId: 999_999));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest);
        Assert.Contains("VehicleId", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task GetSessionsForVehicle_ReturnsOnlyItsOwn_NewestFirst()
    {
        var vehicleId = await api.CreateVehicleAsync();
        var otherVehicleId = await api.CreateVehicleAsync();
        var older = ValidSession(vehicleId);
        var newer = ValidSession(vehicleId);
        await PostAsync(older);
        await PostAsync(newer);
        await PostAsync(ValidSession(otherVehicleId));

        var sessions = await GetSessionsAsync(vehicleId);

        Assert.Equal(
            [newer["sessionId"]!.GetValue<Guid>(), older["sessionId"]!.GetValue<Guid>()],
            sessions.Select(session => session.SessionId));
    }

    [Fact]
    public async Task GetSessionsForVehicle_UnknownVehicle_ReturnsNotFound()
    {
        var response = await _client.GetAsync("/api/vehicles/999999/sessions");

        await response.AssertProblemAsync(HttpStatusCode.NotFound);
    }

    private static JsonObject ValidSession(int vehicleId) => new()
    {
        ["sessionId"] = Guid.NewGuid(),
        ["vehicleId"] = vehicleId,
        ["faultCodes"] = new JsonArray("P0300"),
        ["measurements"] = new JsonArray(new JsonObject
        {
            ["sequenceNumber"] = 1, ["elapsedMs"] = 0, ["rpm"] = 820, ["speed"] = 0,
            ["coolantTemperature"] = 88, ["voltage"] = 14.1
        })
    };

    private Task<HttpResponseMessage> PostAsync(JsonObject session) =>
        _client.PostAsync("/api/sessions", Json.Content(session.ToJsonString()));

    private async Task<List<SessionSummaryResponse>> GetSessionsAsync(int vehicleId) =>
        (await _client.GetFromJsonAsync<List<SessionSummaryResponse>>($"/api/vehicles/{vehicleId}/sessions"))!;
}
