namespace Jtq;

/// <summary>An expected failure, with the message to print and the code to exit with.</summary>
internal sealed class JtqException(ExitCode exitCode, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public ExitCode ExitCode { get; } = exitCode;
}
