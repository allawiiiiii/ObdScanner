namespace ObdScanner.Protocol.Tests;

/// <summary>Messages from the adapter itself. Every parse method must handle them the same way.</summary>
public class AdapterMessageTests
{
    [Theory]
    [InlineData("NO DATA", ObdStatus.NoData)]
    [InlineData("NO DATA\r\r>", ObdStatus.NoData)]
    [InlineData("?", ObdStatus.UnknownCommand)]
    [InlineData("UNABLE TO CONNECT", ObdStatus.UnableToConnect)]
    [InlineData("SEARCHING...\rUNABLE TO CONNECT\r\r>", ObdStatus.UnableToConnect)]
    [InlineData("SEARCHING...", ObdStatus.Searching)]
    [InlineData("", ObdStatus.Empty)]
    [InlineData("   ", ObdStatus.Empty)]
    [InlineData("\r\r>", ObdStatus.Empty)]
    public void AllParseMethods_AdapterMessage_ReturnMatchingStatus(string response, ObdStatus expected)
    {
        Assert.Equal(expected, ObdParser.ParseRpm(response).Status);
        Assert.Equal(expected, ObdParser.ParseSpeed(response).Status);
        Assert.Equal(expected, ObdParser.ParseCoolantTemperature(response).Status);
        Assert.Equal(expected, ObdParser.ParseBatteryVoltage(response).Status);
        Assert.Equal(expected, ObdParser.ParseFaultCodes(response).Status);
    }

    [Fact]
    public void Value_WhenReplyFailed_ThrowsInsteadOfReturningZero()
    {
        var result = ObdParser.ParseRpm("NO DATA");

        Assert.Throws<InvalidOperationException>(() => result.Value);
    }
}
