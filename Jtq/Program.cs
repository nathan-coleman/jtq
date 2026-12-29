using System.Text;
using Jtq;
using Jtq.Output;

var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
var originalEncoding = Console.OutputEncoding;

try
{
    if (!Console.IsOutputRedirected)
    {
        Console.OutputEncoding = utf8;
        Console.CancelKeyPress += (_, _) => RestoreEncoding();
    }

    // JtqCommand flushes the writer. Disposing it would flush again, which throws when the next command in the pipe
    // has already finished.
    var output = new StreamWriter(StandardOutput.Open(), utf8, bufferSize: 32 * 1024);
    return (int)await new JtqCommand(Console.OpenStandardInput, output, OpenError()).Run(args);
}
catch (JtqException exception)
{
    OpenError().WriteLine($"jtq: error: {exception.Message}");
    return (int)exception.ExitCode;
}
finally
{
    RestoreEncoding();
}

// Console.Error uses the terminal's encoding even when stderr is redirected, which garbles text on Windows. It keeps the
// encoding it was created with, so this must be called after the terminal's encoding is set.
TextWriter OpenError() => Console.IsErrorRedirected
    ? new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true }
    : Console.Error;

// On Windows, the encoding belongs to the terminal and would outlive jtq.
void RestoreEncoding()
{
    if (!Console.IsOutputRedirected)
    {
        Console.OutputEncoding = originalEncoding;
    }
}
