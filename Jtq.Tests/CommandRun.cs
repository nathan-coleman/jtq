using System.Text;

namespace Jtq.Tests;

/// <summary>One in-process run of jtq, with what it printed.</summary>
internal sealed class CommandRun
{
    private CommandRun(ExitCode exitCode, string output, string error)
    {
        ExitCode = exitCode;
        Output = output;
        Error = error;
    }

    public ExitCode ExitCode { get; }

    public string Output { get; }

    public string Error { get; }

    public static async Task<CommandRun> Execute(string input, params string[] args)
    {
        using var inputStream = new MemoryStream(Encoding.UTF8.GetBytes(input));
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await new JtqCommand(() => inputStream, output, error).Run(args);
        return new CommandRun(exitCode, output.ToString(), error.ToString());
    }
}
