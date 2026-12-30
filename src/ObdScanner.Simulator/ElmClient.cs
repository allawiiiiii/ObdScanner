using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ObdScanner.Simulator;

/// <summary>Sends commands to the simulator over TCP and reconnects when the connection is lost.</summary>
public sealed class ElmClient(int port) : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private TcpClient? _client;

    /// <summary>
    /// Returns the reply, or an empty text if none came. The next call then reconnects.
    /// Throws SocketException if there is nothing to connect to.
    /// </summary>
    public async Task<string> AskAsync(string command)
    {
        try
        {
            if (_client is null)
            {
                _client = new TcpClient();
                await _client.ConnectAsync(IPAddress.Loopback, port);
                await SendAsync("ATE0"); // echo is on again after every new connection
            }

            return await SendAsync(command);
        }
        catch (Exception e) when (e is IOException or OperationCanceledException)
        {
            // Also after a timeout: a late reply would otherwise be read as the answer to the next command.
            Dispose();
            return "";
        }
    }

    private async Task<string> SendAsync(string command)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var stream = _client!.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(command + "\r"), timeout.Token);

        // A reply can arrive in several packets, but it always ends with >.
        var reply = new StringBuilder();
        var buffer = new byte[1];
        do
        {
            await stream.ReadExactlyAsync(buffer, timeout.Token);
            reply.Append((char)buffer[0]);
        }
        while (buffer[0] != '>');

        return reply.ToString();
    }

    public void Dispose()
    {
        _client?.Dispose();
        _client = null;
    }
}
