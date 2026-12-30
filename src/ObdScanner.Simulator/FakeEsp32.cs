using System.Diagnostics;
using System.Net.Http.Json;
using ObdScanner.Protocol;

namespace ObdScanner.Simulator;

/// <summary>The JSON that the API expects.</summary>
public sealed record SessionUpload(
    Guid SessionId, int VehicleId, IReadOnlyList<string> FaultCodes, List<Reading> Measurements);

/// <summary>One measurement. A value is null if the car gave no usable answer.</summary>
public sealed record Reading(
    int SequenceNumber, int ElapsedMs, double? Rpm, int? Speed, int? CoolantTemperature, double? Voltage);

/// <summary>
/// Does the job of the ESP32. Reading and sending are separate steps, because the real one
/// can not be connected to the adapter and the internet at the same time.
/// </summary>
public static class FakeEsp32
{
    public static async Task<SessionUpload> ReadSessionAsync(int port, int vehicleId, int count, TimeSpan interval)
    {
        using var adapter = new ElmClient(port);
        var clock = Stopwatch.StartNew();
        var faultCodes = await ReadFaultCodesAsync(adapter);

        var readings = new List<Reading>();
        for (var number = 1; number <= count; number++)
        {
            readings.Add(new Reading(
                number,
                (int)clock.ElapsedMilliseconds,
                ValueOrNull(ObdParser.ParseRpm(await adapter.AskAsync("010C"))),
                ValueOrNull(ObdParser.ParseSpeed(await adapter.AskAsync("010D"))),
                ValueOrNull(ObdParser.ParseCoolantTemperature(await adapter.AskAsync("0105"))),
                ValueOrNull(ObdParser.ParseBatteryVoltage(await adapter.AskAsync("ATRV")))));

            await Task.Delay(interval);
        }

        // Created here and not by the API, so that the same session can safely be sent again.
        return new SessionUpload(Guid.NewGuid(), vehicleId, faultCodes, readings);
    }

    public static Task<HttpResponseMessage> SendAsync(HttpClient api, SessionUpload session) =>
        api.PostAsJsonAsync("/api/sessions", session);

    // A missing measurement is fine, but missing fault codes are not:
    // an empty list would look like a car without faults.
    private static async Task<IReadOnlyList<string>> ReadFaultCodesAsync(ElmClient adapter)
    {
        const int maxAttempts = 3;
        for (var attempt = 1; ; attempt++)
        {
            var result = ObdParser.ParseFaultCodes(await adapter.AskAsync("03"));
            if (result.IsOk)
                return result.Value;

            if (attempt == maxAttempts)
                throw new InvalidOperationException($"Could not read fault codes: {result.Status}.");
        }
    }

    private static T? ValueOrNull<T>(ObdResult<T> result) where T : struct =>
        result.IsOk ? result.Value : null;
}
