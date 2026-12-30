using System.Net.NetworkInformation;
using System.Net.Sockets;
using ObdScanner.Simulator;

const int Port = 35000;

if (args is ["send", var idText] && int.TryParse(idText, out var vehicleId))
    return await ReadAndSendAsync(vehicleId);

Scenario? scenario = (args.Length > 0 ? args[0] : "idle") switch
{
    "idle" => Scenario.Idle,
    "driving" => Scenario.Driving,
    "fault" => Scenario.Fault,
    "ignition-off" => Scenario.IgnitionOff,
    "flaky" => Scenario.Flaky,
    _ => null
};

var seed = 1;
if (scenario is null || (args.Length > 1 && !int.TryParse(args[1], out seed)))
{
    Console.Error.WriteLine("Usage: ObdScanner.Simulator [idle|driving|fault|ignition-off|flaky [seed]]");
    Console.Error.WriteLine("       ObdScanner.Simulator send <vehicleId>");
    return 1;
}

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // let the server stop by itself instead of killing the process
    shutdown.Cancel();
};

SimulatorServer server;
try
{
    server = new SimulatorServer(scenario.Value, Port, seed);
}
catch (SocketException e)
{
    Console.Error.WriteLine($"Could not listen on port {Port}: {e.Message}");
    return 1;
}

Console.WriteLine($"ELM327 simulator, scenario {scenario}{(scenario == Scenario.Flaky ? $", seed {seed}" : "")}");
Console.WriteLine($"Listening on 127.0.0.1:{Port} (this computer)");
foreach (var address in GetNetworkAddresses())
    Console.WriteLine($"Listening on {address}:{Port} (same network)");
Console.WriteLine("Press Ctrl+C to stop.");

await server.RunAsync(shutdown.Token);
return 0;

// Does what the ESP32 will do: reads from a simulator that is already running, then sends to the API.
static async Task<int> ReadAndSendAsync(int vehicleId)
{
    var apiKey = Environment.GetEnvironmentVariable("ApiKey");
    if (string.IsNullOrWhiteSpace(apiKey))
    {
        Console.Error.WriteLine("Set the environment variable ApiKey to the same key as the API uses.");
        return 1;
    }

    try
    {
        Console.WriteLine($"Reading 30 measurements from port {Port}...");
        var session = await FakeEsp32.ReadSessionAsync(Port, vehicleId, count: 30, TimeSpan.FromMilliseconds(200));
        Console.WriteLine($"Fault codes: {(session.FaultCodes.Count == 0 ? "none" : string.Join(", ", session.FaultCodes))}");

        using var api = new HttpClient { BaseAddress = new Uri("http://localhost:5080") };
        api.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        using var response = await FakeEsp32.SendAsync(api, session);

        Console.WriteLine($"API answered {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception e) when (e is SocketException or HttpRequestException or InvalidOperationException)
    {
        Console.Error.WriteLine($"Failed: {e.Message}");
        return 1;
    }
}

static IEnumerable<string> GetNetworkAddresses() =>
    NetworkInterface.GetAllNetworkInterfaces()
        .Where(network => network.OperationalStatus == OperationalStatus.Up
                       && network.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(network => network.GetIPProperties().UnicastAddresses)
        .Where(unicast => unicast.Address.AddressFamily == AddressFamily.InterNetwork)
        .Select(unicast => unicast.Address.ToString());
