using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Jtq.Output;

internal static class StandardOutput
{
    private const int WindowsStandardOutputId = -11;
    private const int UnixStandardOutputDescriptor = 1;

    private const int WindowsBrokenPipe = unchecked((int)0x8007006D);
    private const int WindowsPipeClosing = unchecked((int)0x800700E8);
    private const int WindowsPipeNotConnected = unchecked((int)0x800700E9);
    private const int UnixBrokenPipe = 32;

    /// <summary>
    /// Opens stdout so that writing to a closed pipe throws. The stream from <see cref="Console"/> ignores a closed
    /// pipe, which would leave jtq reading endless input after a command such as head has finished.
    /// </summary>
    public static Stream Open()
    {
        try
        {
            return Console.IsOutputRedirected ? OpenRedirected() : Console.OpenStandardOutput();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new JtqException(ExitCode.InvalidInput, $"cannot open the output: {exception.Message}", exception);
        }
    }

    public static bool IsClosedPipe(IOException exception) => OperatingSystem.IsWindows()
        ? exception.HResult is WindowsBrokenPipe or WindowsPipeClosing or WindowsPipeNotConnected
        : exception.HResult == UnixBrokenPipe;

    private static Stream OpenRedirected()
    {
        var descriptor = OperatingSystem.IsWindows() ? GetStdHandle(WindowsStandardOutputId) : UnixStandardOutputDescriptor;
        var stream = new FileStream(new SafeFileHandle(descriptor, ownsHandle: false), FileAccess.Write, bufferSize: 0);

        // A FileStream tracks its own position in a regular file, so it could overwrite what other commands write there.
        return stream.CanSeek ? Console.OpenStandardOutput() : stream;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GetStdHandle(int standardHandleId);
}
