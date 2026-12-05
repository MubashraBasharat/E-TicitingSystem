namespace SmartETicketing.Data;

/// <summary>
/// Thrown by the repositories instead of a raw SqlException, so forms never touch SQL types.
/// Message is safe to show to the user (e.g. "You can hold at most 6 tickets for one event.").
/// </summary>
public class DatabaseOperationException : Exception
{
    public int ErrorNumber { get; }

    public DatabaseOperationException(string message, int errorNumber, Exception? inner = null)
        : base(message, inner)
    {
        ErrorNumber = errorNumber;
    }
}
