using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ObdScanner.Simulator.Tests;

/// <summary>Starts a simulator on a free port and connects to it with a TcpClient.</summary>
public sealed class SimulatorConnection : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _shutdown = new();
    private readonly SimulatorServer _server;
    private readonly Task _serverTask;
    private TcpClient _client = new();

    private SimulatorConnection(SimulatorServer server)
    {
        _server = server;
        _serverTask = server.RunAsync(_shutdown.Token);
    }

    public static async Task<SimulatorConnection> StartAsync(Scenario scenario, int seed = 1, TimeSpan? slowDelay = null)
    {
        var connection = new SimulatorConnection(new SimulatorServer(scenario, port: 0, seed, slowDelay));
        await connection.ReconnectAsync();
        return connection;
    }

    public async Task ReconnectAsync()
    {
        _client.Dispose();
        _client = new TcpClient { NoDelay = true }; // send small packets at once instead of merging them
        await _client.ConnectAsync(IPAddress.Loopback, _server.Port);
    }

    public async Task<string> SendAsync(string command)
    {
        await WriteAsync(command + "\r");
        return await ReadReplyAsync();
    }

    public async Task WriteAsync(string text) =>
        await _client.GetStream().WriteAsync(Encoding.ASCII.GetBytes(text));

    /// <summary>Reads up to and including the > prompt. Throws IOException if the connection is closed.</summary>
    public async Task<string> ReadReplyAsync()
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var reply = new StringBuilder();
        var buffer = new byte[1];

        while (reply.Length == 0 || reply[^1] != '>')
        {
            await _client.GetStream().ReadExactlyAsync(buffer, timeout.Token);
            reply.Append((char)buffer[0]);
        }

        return reply.ToString();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _shutdown.CancelAsync();
        await _serverTask;
        _shutdown.Dispose();
    }
}
