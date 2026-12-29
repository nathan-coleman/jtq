using System.Diagnostics;
using System.Text;

namespace Jtq.Tests;

/// <summary>Runs jtq as its own process, for behavior that depends on real pipes.</summary>
public class JtqProcessTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Theory]
    [InlineData("""{"a":1}""", "", ExitCode.Success)]
    [InlineData("""{"a":"x"} {"a":1}""", "jtq: error: T0412", ExitCode.EvaluationFailed)]
    public async Task Stops_when_the_next_command_closes_the_pipe(string input, string expectedError, object expectedExitCode)
    {
        using var process = Start("$sum(a)");
        var errorReading = process.StandardError.ReadToEndAsync();

        await process.StandardInput.WriteLineAsync(input);
        Assert.Equal("1", await process.StandardOutput.ReadLineAsync().WaitAsync(Timeout));
        process.StandardOutput.Close();

        await WriteUntilClosed(process.StandardInput).WaitAsync(Timeout);
        await process.WaitForExitAsync().WaitAsync(Timeout);

        var error = await errorReading;
        Assert.StartsWith(expectedError, error);
        Assert.Equal(expectedError == "" ? 0 : 1, error.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Equal(expectedExitCode, (ExitCode)process.ExitCode);
    }

    [Fact]
    public async Task Writes_utf8_without_a_byte_order_mark_or_carriage_returns()
    {
        using var process = Start("$");
        await process.StandardInput.WriteAsync("\"é😀\"");
        process.StandardInput.Close();

        using var output = new MemoryStream();
        await process.StandardOutput.BaseStream.CopyToAsync(output).WaitAsync(Timeout);
        await process.WaitForExitAsync().WaitAsync(Timeout);

        Assert.Equal("\"é😀\"\n"u8.ToArray(), output.ToArray());
        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    public async Task Prints_each_result_while_the_input_is_open()
    {
        using var process = Start("a");

        foreach (var number in new[] { "1", "2" })
        {
            await process.StandardInput.WriteLineAsync($$"""{"a":{{number}}}""");
            await process.StandardInput.FlushAsync();

            Assert.Equal(number, await process.StandardOutput.ReadLineAsync().WaitAsync(Timeout));
        }

        process.StandardInput.Close();
        await process.WaitForExitAsync().WaitAsync(Timeout);
        Assert.Equal(0, process.ExitCode);
    }

    [Fact]
    public async Task Prints_one_error_line_and_sets_the_exit_code()
    {
        using var process = Start("a");
        await process.StandardInput.WriteAsync("""{"a":1} {""");
        process.StandardInput.Close();

        var error = await process.StandardError.ReadToEndAsync().WaitAsync(Timeout);
        await process.WaitForExitAsync().WaitAsync(Timeout);

        Assert.Equal("1\n", await process.StandardOutput.ReadToEndAsync());
        Assert.StartsWith("jtq: error: invalid JSON in stdin", error);
        Assert.Single(error.TrimEnd().Split('\n'));
        Assert.Equal((int)ExitCode.InvalidInput, process.ExitCode);
    }

    [Fact]
    public async Task Writes_errors_as_utf8_without_a_byte_order_mark()
    {
        using var process = Start("$error($)");
        await process.StandardInput.WriteAsync("\"é😀\"");
        process.StandardInput.Close();

        using var error = new MemoryStream();
        await process.StandardError.BaseStream.CopyToAsync(error).WaitAsync(Timeout);
        await process.WaitForExitAsync().WaitAsync(Timeout);

        Assert.StartsWith("jtq: error: D3137: é😀", Encoding.UTF8.GetString(error.ToArray()));
    }

    [Fact]
    public async Task Appends_to_a_file()
    {
        var file = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(file, "first\n");

            var command = $"dotnet \"{typeof(JtqCommand).Assembly.Location}\" -n 1 >> \"{file}\"";
            var startInfo = OperatingSystem.IsWindows()
                ? new ProcessStartInfo("cmd", $"/s /c \"{command}\"")
                : new ProcessStartInfo("sh", ["-c", command]);
            using var process = Start(startInfo);
            await process.WaitForExitAsync().WaitAsync(Timeout);

            Assert.Equal("first\n1\n", await File.ReadAllTextAsync(file));
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static Process Start(string expression)
    {
        var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        return Start(new ProcessStartInfo("dotnet", [typeof(JtqCommand).Assembly.Location, expression])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = utf8,
            StandardOutputEncoding = utf8,
        });
    }

    private static TestProcess Start(ProcessStartInfo startInfo)
    {
        var process = new TestProcess { StartInfo = startInfo };
        process.Start();
        return process;
    }

    private static async Task WriteUntilClosed(StreamWriter input)
    {
        try
        {
            while (true)
            {
                await input.WriteLineAsync("""{"a":1}""");
                await input.FlushAsync();
            }
        }
        catch (IOException)
        {
            // jtq has exited and closed its input.
        }
    }

    /// <summary>Stops when disposed, so that a failed test leaves nothing running.</summary>
    private sealed class TestProcess : Process
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing && !HasExited)
            {
                Kill(entireProcessTree: true);
            }

            base.Dispose(disposing);
        }
    }
}
