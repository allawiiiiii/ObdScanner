using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ObdScanner.Simulator;

/// <summary>TCP server that acts as an ELM327 adapter with WiFi.</summary>
public sealed class SimulatorServer
{
    private const string EndOfReply = "\r\r>";

    private readonly Scenario _scenario;
    private readonly int _seed;
    private readonly TimeSpan _slowDelay;
    private readonly TcpListener _listener;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <param name="port">0 lets the operating system pick a free port, which the tests use.</param>
    /// <param name="seed">Only used by the flaky scenario. Same seed, same problems in the same order.</param>
    /// <param name="slowDelay">How long a slow reply takes in the flaky scenario. Default is 2 seconds.</param>
    public SimulatorServer(Scenario scenario, int port, int seed = 1, TimeSpan? slowDelay = null)
    {
        _scenario = scenario;
        _seed = seed;
        _slowDelay = slowDelay ?? TimeSpan.FromSeconds(2);

        // Any = all network interfaces, so that an ESP32 on the same network can connect.
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>Accepts connections until the token is cancelled.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            for (var connection = 0; ; connection++)
            {
                var client = await _listener.AcceptTcpClientAsync(cancellationToken);

                // A new seed for each connection. Otherwise a client that was disconnected
                // would meet exactly the same problems again every time it reconnects.
                var random = new Random(_seed + connection);

                // Not awaited, so that a client that hangs does not block the next one.
                _ = HandleClientAsync(client, random, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
        finally
        {
            _listener.Stop();
        }
    }

    private async Task HandleClientAsync(TcpClient client, Random random, CancellationToken cancellationToken)
    {
        using var _ = client;
        try
        {
            var stream = client.GetStream();
            var session = new ElmSession();
            var command = new StringBuilder();
            var buffer = new byte[256];

            // TCP is a stream of bytes, not messages. One read can contain half a command
            // or several, so characters are collected until \r arrives.
            int count;
            while ((count = await stream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                foreach (var character in Encoding.ASCII.GetString(buffer, 0, count))
                {
                    if (character != '\r')
                    {
                        command.Append(character);
                        continue;
                    }

                    var reply = session.Execute(command.ToString(), CarState.Get(_scenario, _clock.Elapsed));
                    command.Clear();

                    if (_scenario == Scenario.Flaky)
                    {
                        switch (random.Next(10))
                        {
                            case 0:
                                return; // closes the connection without answering
                            case 1:
                                reply = reply[..(reply.Length / 2)];
                                break;
                            case 2:
                                await Task.Delay(_slowDelay, cancellationToken);
                                break;
                        }
                    }

                    await stream.WriteAsync(Encoding.ASCII.GetBytes(reply + EndOfReply), cancellationToken);
                }
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException)
        {
            // The client disconnected, or the simulator is shutting down.
        }
    }
}
