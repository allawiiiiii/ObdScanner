namespace ObdScanner.Protocol;

/// <summary>
/// The result of parsing a reply: either a value, or a status that says why there is none.
/// </summary>
public sealed class ObdResult<T>
{
    private readonly T? _value;

    private ObdResult(ObdStatus status, T? value)
    {
        Status = status;
        _value = value;
    }

    public ObdStatus Status { get; }

    public bool IsOk => Status == ObdStatus.Ok;

    /// <summary>
    /// The parsed value. Throws if there is none, so that a failed reading
    /// can never be mistaken for a real 0.
    /// </summary>
    public T Value => IsOk
        ? _value!
        : throw new InvalidOperationException($"No value available, status is {Status}.");

    internal static ObdResult<T> Success(T value) => new(ObdStatus.Ok, value);

    internal static ObdResult<T> Failure(ObdStatus status) => new(status, default);
}
