using System.Globalization;

namespace ObdScanner.Protocol.Tests;

public class BatteryVoltageTests
{
    [Theory]
    [InlineData("12.6V", 12.6)]
    [InlineData("12.6V\r\r>", 12.6)]
    [InlineData("0.0V", 0)]
    public void ParseBatteryVoltage_ValidReply_ReturnsVolts(string response, double expected)
    {
        var result = ObdParser.ParseBatteryVoltage(response);

        Assert.Equal(ObdStatus.Ok, result.Status);
        Assert.Equal(expected, result.Value);
    }

    [Theory]
    [InlineData("sv-SE")]
    [InlineData("en-US")]
    public void ParseBatteryVoltage_AnyComputerLanguage_ReturnsSameValue(string culture)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);

            Assert.Equal(12.6, ObdParser.ParseBatteryVoltage("12.6V").Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData("12.6")]  // V missing, so the reply was cut off
    [InlineData("12.")]
    [InlineData("V")]
    [InlineData("12,6V")]
    public void ParseBatteryVoltage_BrokenReply_ReturnsMalformed(string response)
    {
        Assert.Equal(ObdStatus.Malformed, ObdParser.ParseBatteryVoltage(response).Status);
    }
}
