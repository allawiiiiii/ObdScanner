namespace ObdScanner.Protocol;

/// <summary>What a reply from the ELM327 adapter turned out to be.</summary>
public enum ObdStatus
{
    /// <summary>The reply was understood and has a value.</summary>
    Ok,

    /// <summary>"NO DATA": the car did not answer, or does not support the command.</summary>
    NoData,

    /// <summary>"?": the adapter did not understand the command.</summary>
    UnknownCommand,

    /// <summary>"UNABLE TO CONNECT": no contact with the car, for example ignition off.</summary>
    UnableToConnect,

    /// <summary>"SEARCHING..." and nothing more: the adapter is still looking for the car's protocol.</summary>
    Searching,

    /// <summary>The reply had no content.</summary>
    Empty,

    /// <summary>The reply was cut off, or is not an answer to the command that was sent.</summary>
    Malformed,

    /// <summary>
    /// The reply has several lines that can not be read. This happens with three or more fault
    /// codes from one control unit, or when several control units answer a command such as 010C.
    /// </summary>
    MultiLineNotSupported
}
