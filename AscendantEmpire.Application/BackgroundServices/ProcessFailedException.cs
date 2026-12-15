using AscendantEmpire.Application.Common;

namespace AscendantEmpire.Application.BackgroundServices;

/// <summary>
/// Fails a background job with a message written for the person who started it.
/// </summary>
/// <remarks>
/// A job's recorded error is shown to the user, so this type is what separates a message meant for them — an archive that needs re-exporting, say — from that of any
/// other exception, which is kept to the log.
/// </remarks>
public sealed class ProcessFailedException(string message, Exception? innerException = null) : Exception(message, innerException)
{
    /// <summary>
    /// The error to record against a job that <paramref name="exception"/> ended.
    /// </summary>
    /// <param name="exception">What ended the job.</param>
    /// <param name="correlationId">The id the exception was logged with.</param>
    public static string GetRecordedError(Exception exception, string correlationId)
        => exception is ProcessFailedException ? exception.Message : UnexpectedError.GetMessage(correlationId);
}
