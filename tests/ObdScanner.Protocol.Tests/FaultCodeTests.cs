namespace ObdScanner.Protocol.Tests;

public class FaultCodeTests
{
    [Theory]
    [InlineData("43 02 03 00 01 33")]
    [InlineData("430203000133")]
    public void ParseFaultCodes_TwoCodes_ReturnsBoth(string response)
    {
        var result = ObdParser.ParseFaultCodes(response);

        Assert.Equal(ObdStatus.Ok, result.Status);
        Assert.Equal(["P0300", "P0133"], result.Value);
    }

    [Fact]
    public void ParseFaultCodes_TwoControlUnits_ReturnsCodesFromBoth()
    {
        var result = ObdParser.ParseFaultCodes("43 01 03 00\r43 01 C1 00\r\r>");

        Assert.Equal(ObdStatus.Ok, result.Status);
        Assert.Equal(["P0300", "U0100"], result.Value);
    }

    [Fact]
    public void ParseFaultCodes_NoCodes_ReturnsEmptyList()
    {
        var result = ObdParser.ParseFaultCodes("43 00");

        Assert.Equal(ObdStatus.Ok, result.Status);
        Assert.Empty(result.Value);
    }

    [Theory]
    [InlineData("43 01 00 00", "P0000")]
    [InlineData("43 01 3F FF", "P3FFF")]
    [InlineData("43 01 40 00", "C0000")]
    [InlineData("43 01 80 00", "B0000")]
    [InlineData("43 01 C0 00", "U0000")]
    [InlineData("43 01 FF FF", "U3FFF")]
    public void ParseFaultCodes_FirstTwoBits_DecideTheLetter(string response, string expected)
    {
        Assert.Equal([expected], ObdParser.ParseFaultCodes(response).Value);
    }

    [Theory]
    [InlineData("43")]
    [InlineData("43 02 03 00")]          // says two codes, contains one
    [InlineData("43 02 03 00 01")]       // cut off in the middle of a code
    [InlineData("43 01 03 00 01 33")]    // says one code, contains two
    [InlineData("41 00")]                // not a mode 03 reply
    [InlineData("43 03 00 01 33 00 00")] // older car without CAN, no count byte
    [InlineData("43 01 03 00\r43 02 01 33")] // second control unit is cut off
    public void ParseFaultCodes_BrokenReply_ReturnsMalformed(string response)
    {
        Assert.Equal(ObdStatus.Malformed, ObdParser.ParseFaultCodes(response).Status);
    }

    [Theory]
    [InlineData("008\r0: 43 03 03 00 01 33\r1: 04 20 00 00 00 00 00\r\r>")]    // three codes
    public void ParseFaultCodes_SeveralLines_ReturnsMultiLineNotSupported(string response)
    {
        Assert.Equal(ObdStatus.MultiLineNotSupported, ObdParser.ParseFaultCodes(response).Status);
    }
}
