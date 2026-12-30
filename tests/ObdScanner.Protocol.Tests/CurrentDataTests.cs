namespace ObdScanner.Protocol.Tests;

public class CurrentDataTests
{
    [Theory]
    [InlineData("41 0C 1A F8", 1726)]
    [InlineData("410C1AF8", 1726)]
    [InlineData("41 0C 1A F8\r\r>", 1726)]
    [InlineData("SEARCHING...\r41 0C 1A F8\r\r>", 1726)]
    [InlineData("41 0C 00 00", 0)]
    [InlineData("41 0C 00 01", 0.25)]
    [InlineData("41 0C FF FF", 16383.75)]
    public void ParseRpm_ValidReply_ReturnsRpm(string response, double expected)
    {
        var result = ObdParser.ParseRpm(response);

        Assert.Equal(ObdStatus.Ok, result.Status);
        Assert.Equal(expected, result.Value);
    }

    [Theory]
    [InlineData("41 05 7B", 83)]
    [InlineData("41057B", 83)]
    [InlineData("41 05 00", -40)]
    [InlineData("41 05 FF", 215)]
    public void ParseCoolantTemperature_ValidReply_ReturnsCelsius(string response, int expected)
    {
        var result = ObdParser.ParseCoolantTemperature(response);

        Assert.Equal(ObdStatus.Ok, result.Status);
        Assert.Equal(expected, result.Value);
    }

    [Theory]
    [InlineData("41 0C 1A")]       // last byte missing
    [InlineData("41 0C 1A F")]     // cut off in the middle of a byte
    [InlineData("41 0C 1A F8 00")] // one byte too many
    [InlineData("41 0D 32")]       // answer to a different command
    [InlineData("7F 01 0C 12")]    // right length, but not a mode 01 reply
    [InlineData("41 0C 1A XX")]    // not hex
    [InlineData("41")]
    [InlineData("NO DA")]
    public void ParseRpm_BrokenReply_ReturnsMalformed(string response)
    {
        Assert.Equal(ObdStatus.Malformed, ObdParser.ParseRpm(response).Status);
    }
}
