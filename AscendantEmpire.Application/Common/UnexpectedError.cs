namespace AscendantEmpire.Application.Common;

/// <summary>
/// What a caller is told about an exception nobody anticipated: a reference to quote, and nothing about the cause.
/// </summary>
/// <remarks>
/// An exception's own message is as likely to name a table, a file path or a connection as it is to help, so it belongs in the log. Whoever catches the exception logs
/// it with the same correlation id, in the message template itself, because the log file renders nothing else.
/// </remarks>
public static class UnexpectedError
{
    /// <summary>
    /// How many characters of a generated GUID make up a correlation id.
    /// </summary>
    /// <remarks>
    /// Short enough to read off a screen and quote in a bug report, and still four billion values wide — far beyond anything one rolling log file will hold,
    /// which is all the uniqueness this has to provide. The id only has to find one exception among thirty days of entries.
    /// </remarks>
    private const int _CORRELATION_ID_LENGTH = 8;

    public static string CreateCorrelationId() => Guid.NewGuid().ToString("N")[.._CORRELATION_ID_LENGTH];

    /// <summary>
    /// The sentence the caller is given, worded exactly as the API's <c>GlobalExceptionHandler</c> words it.
    /// </summary>
    public static string GetMessage(string correlationId) => $"An unexpected error occurred. Quote reference {correlationId} when reporting it.";
}
