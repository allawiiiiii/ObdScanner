using System.Globalization;

namespace ObdScanner.Protocol;

/// <summary>
/// Parses text replies from an ELM327 adapter. Echo must be off (ATE0),
/// otherwise the echoed command counts as an extra line.
/// </summary>
public static class ObdParser
{
    // A reply starts with the requested mode + 0x40: mode 01 answers 41, mode 03 answers 43.
    private const byte CurrentDataReply = 0x41;
    private const byte FaultCodesReply = 0x43;

    /// <summary>Command 010C. Engine speed in rpm.</summary>
    public static ObdResult<double> ParseRpm(string response) =>
        ParseCurrentData(response, pid: 0x0C, dataLength: 2, data => (256 * data[0] + data[1]) / 4.0);

    /// <summary>Command 010D. Vehicle speed in km/h.</summary>
    public static ObdResult<int> ParseSpeed(string response) =>
        ParseCurrentData(response, pid: 0x0D, dataLength: 1, data => (int)data[0]);

    /// <summary>Command 0105. Coolant temperature in °C.</summary>
    public static ObdResult<int> ParseCoolantTemperature(string response) =>
        ParseCurrentData(response, pid: 0x05, dataLength: 1, data => data[0] - 40);

    /// <summary>Command ATRV. Battery voltage in volts.</summary>
    public static ObdResult<double> ParseBatteryVoltage(string response)
    {
        var line = ReadSingleLine(response);
        if (!line.IsOk)
            return ObdResult<double>.Failure(line.Status);

        // The V comes last, so if it is missing the reply was cut off.
        if (!line.Value.EndsWith('V'))
            return ObdResult<double>.Failure(ObdStatus.Malformed);

        // InvariantCulture: always a decimal point, also on a Swedish computer.
        return double.TryParse(line.Value[..^1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var volts)
            ? ObdResult<double>.Success(volts)
            : ObdResult<double>.Failure(ObdStatus.Malformed);
    }

    /// <summary>Command 03. Stored fault codes, for example P0300. An empty list means no faults.</summary>
    /// <remarks>
    /// Only the CAN format is supported: 43, number of codes, then two bytes per code.
    /// Older cars without CAN answer without the count byte: 43, then always three codes
    /// padded with zeros. That is 7 bytes, while a CAN reply always has an even number of
    /// bytes, so an old reply becomes Malformed and never wrong codes.
    /// </remarks>
    public static ObdResult<IReadOnlyList<string>> ParseFaultCodes(string response)
    {
        var lines = ReadLines(response);
        if (!lines.IsOk)
            return ObdResult<IReadOnlyList<string>>.Failure(lines.Status);

        // Three or more codes from one control unit come in numbered parts: 0:, 1: and so on.
        if (lines.Value.Any(line => line.Contains(':')))
            return ObdResult<IReadOnlyList<string>>.Failure(ObdStatus.MultiLineNotSupported);

        var codes = new List<string>();
        foreach (var line in lines.Value)
        {
            if (!TryReadHex(line, out var bytes)
                || bytes.Length < 2
                || bytes[0] != FaultCodesReply
                || bytes.Length != 2 + bytes[1] * 2)
            {
                return ObdResult<IReadOnlyList<string>>.Failure(ObdStatus.Malformed);
            }

            for (var i = 2; i < bytes.Length; i += 2)
                codes.Add(DecodeFaultCode(bytes[i], bytes[i + 1]));
        }

        return ObdResult<IReadOnlyList<string>>.Success(codes);
    }

    // Example: 01 33 -> 00 00 0001 0011 0011 -> P 0 1 33 -> P0133
    private static string DecodeFaultCode(byte first, byte second)
    {
        var letter = "PCBU"[first >> 6];           // bits 7-6: powertrain, chassis, body, network
        var firstDigit = (first >> 4) & 0b11;      // bits 5-4: 0-3
        var secondDigit = first & 0b1111;          // bits 3-0: one hex digit
        return $"{letter}{firstDigit}{secondDigit:X}{second:X2}";
    }

    // All mode 01 replies look the same: 41, the PID that was asked for, then the data bytes.
    private static ObdResult<T> ParseCurrentData<T>(string response, byte pid, int dataLength, Func<byte[], T> convert)
    {
        var line = ReadSingleLine(response);
        if (!line.IsOk)
            return ObdResult<T>.Failure(line.Status);

        if (!TryReadHex(line.Value, out var bytes)
            || bytes.Length != 2 + dataLength
            || bytes[0] != CurrentDataReply
            || bytes[1] != pid)
        {
            return ObdResult<T>.Failure(ObdStatus.Malformed);
        }

        return ObdResult<T>.Success(convert(bytes[2..]));
    }

    // For commands where only one answer makes sense, such as rpm.
    private static ObdResult<string> ReadSingleLine(string response)
    {
        var lines = ReadLines(response);
        if (!lines.IsOk)
            return ObdResult<string>.Failure(lines.Status);

        return lines.Value.Length == 1
            ? ObdResult<string>.Success(lines.Value[0])
            : ObdResult<string>.Failure(ObdStatus.MultiLineNotSupported);
    }

    // Strips line breaks and the > prompt, and recognizes the adapter's own messages.
    private static ObdResult<string[]> ReadLines(string response)
    {
        // The adapter often writes SEARCHING... before the real answer to the first command.
        var withoutSearching = response.Replace("SEARCHING...", "");

        var lines = withoutSearching.Split(
            ['\r', '\n', '>'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (lines.Length == 0)
        {
            var wasSearching = withoutSearching.Length != response.Length;
            return ObdResult<string[]>.Failure(wasSearching ? ObdStatus.Searching : ObdStatus.Empty);
        }

        return lines[0] switch
        {
            "NO DATA" => ObdResult<string[]>.Failure(ObdStatus.NoData),
            "?" => ObdResult<string[]>.Failure(ObdStatus.UnknownCommand),
            "UNABLE TO CONNECT" => ObdResult<string[]>.Failure(ObdStatus.UnableToConnect),
            _ => ObdResult<string[]>.Success(lines)
        };
    }

    // Accepts both "41 0C 1A F8" and "410C1AF8".
    private static bool TryReadHex(string text, out byte[] bytes)
    {
        var hex = text.Replace(" ", "");
        var isValid = hex.Length % 2 == 0 && hex.All(char.IsAsciiHexDigit);
        bytes = isValid ? Convert.FromHexString(hex) : [];
        return isValid;
    }
}
