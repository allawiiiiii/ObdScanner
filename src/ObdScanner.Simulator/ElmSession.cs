using System.Globalization;

namespace ObdScanner.Simulator;

/// <summary>
/// Answers commands the way an ELM327 does. Knows nothing about TCP.
/// Each connection has its own session, because echo and spaces are settings of the session.
/// </summary>
public sealed class ElmSession
{
    private bool _echo = true;
    private bool _spaces = true;

    /// <summary>Returns the reply without the ending \r\r>, which the server adds.</summary>
    public string Execute(string rawCommand, CarState car)
    {
        // Decided before the command runs: the reply to ATE0 itself is still echoed.
        var echo = _echo ? rawCommand + "\r" : "";

        // The ELM327 ignores spaces, line feeds and upper/lower case.
        var command = string.Concat(rawCommand.Where(c => c > ' ')).ToUpperInvariant();

        return echo + (command.StartsWith("AT") ? AnswerAdapterCommand(command, car) : AnswerCarCommand(command, car));
    }

    private string AnswerAdapterCommand(string command, CarState car)
    {
        switch (command)
        {
            case "ATZ":
                ResetSettings();
                return "ELM327 v1.5";

            case "ATD":
                ResetSettings();
                return "OK";

            case "ATE0" or "ATE1":
                _echo = command == "ATE1";
                return "OK";

            case "ATS0" or "ATS1":
                _spaces = command == "ATS1";
                return "OK";

            // Accepted, but they do not change the replies in this simulator.
            case "ATL0" or "ATL1" or "ATH0" or "ATH1" or "ATSP0":
                return "OK";

            // Measured by the adapter itself, so it works with the ignition off.
            case "ATRV":
                return car.Voltage.ToString("F1", CultureInfo.InvariantCulture) + "V";

            default:
                return "?";
        }
    }

    private string AnswerCarCommand(string command, CarState car)
    {
        byte[]? reply = command switch
        {
            "0100" => [0x41, 0x00, 0xBE, 0x3E, 0xA8, 0x13], // which commands the car supports
            "0105" => [0x41, 0x05, (byte)(car.CoolantTemperature + 40)],
            "010C" => [0x41, 0x0C, .. ToTwoBytes(car.Rpm * 4)],
            "010D" => [0x41, 0x0D, (byte)car.Speed],
            "03" => [0x43, (byte)car.FaultCodes.Length, .. car.FaultCodes.SelectMany(code => ToTwoBytes(code))],
            _ => null
        };

        if (reply is null)
            return "?";

        if (!car.IgnitionOn)
            return "UNABLE TO CONNECT";

        return string.Join(_spaces ? " " : "", reply.Select(b => b.ToString("X2")));
    }

    private static byte[] ToTwoBytes(int value) => [(byte)(value >> 8), (byte)value];

    private void ResetSettings()
    {
        _echo = true;
        _spaces = true;
    }
}
