using System.Diagnostics;

namespace ObdScanner.Simulator.Tests;

public class FlakyTests
{
    private const string NormalReply = "010D\r41 0D 00\r\r>";
    private const string CutOffReply = "010D\r4\r\r>";
    private const string Dropped = "dropped";

    [Fact]
    public async Task SameSeed_GivesSameProblemsInSameOrder()
    {
        Assert.Equal(await RunAsync(seed: 42), await RunAsync(seed: 42));
    }

    [Fact]
    public async Task DifferentSeeds_GiveDifferentProblems()
    {
        Assert.NotEqual(await RunAsync(seed: 1), await RunAsync(seed: 2));
    }

    [Fact]
    public async Task Replies_AreNormalCutOffOrDropped()
    {
        var outcomes = await RunAsync(seed: 42);

        Assert.Equal(new HashSet<string> { NormalReply, CutOffReply, Dropped }, outcomes.ToHashSet());
    }

    [Fact]
    public async Task SomeReplies_AreSlow()
    {
        var slowDelay = TimeSpan.FromMilliseconds(300);
        var timer = Stopwatch.StartNew();

        await RunAsync(seed: 42, slowDelay);

        // Only a lower limit, so a slow build server can not make the test fail.
        Assert.True(timer.Elapsed >= slowDelay, $"Took only {timer.Elapsed.TotalMilliseconds} ms");
    }

    // Sends the same command 60 times, reconnects when needed, and writes down what happened.
    private static async Task<List<string>> RunAsync(int seed, TimeSpan slowDelay = default)
    {
        await using var simulator = await SimulatorConnection.StartAsync(Scenario.Flaky, seed, slowDelay);

        var outcomes = new List<string>();
        for (var i = 0; i < 60; i++)
        {
            try
            {
                outcomes.Add(await simulator.SendAsync("010D"));
            }
            catch (IOException)
            {
                outcomes.Add(Dropped);
                await simulator.ReconnectAsync();
            }
        }

        return outcomes;
    }
}
