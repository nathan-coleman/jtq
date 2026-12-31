using System.Reflection;
using System.Text.RegularExpressions;
using Jsonata.Net.Native.Json;
using Jtq.CommandLine;
using Jtq.Evaluation;
using Jtq.Input;
using Jtq.Output;

namespace Jtq;

internal sealed partial class JtqCommand(Func<Stream> openInput, TextWriter output, TextWriter error)
{
    private bool _hasEvaluationFailed;

    public async Task<ExitCode> Run(IEnumerable<string> args)
    {
        try
        {
            return await RunArguments(args);
        }
        catch (IOException exception) when (StandardOutput.IsClosedPipe(exception))
        {
            return _hasEvaluationFailed ? ExitCode.EvaluationFailed : ExitCode.Success;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            PrintError($"cannot write the output: {exception.Message}");
            return ExitCode.InvalidInput;
        }
    }

    private async Task<ExitCode> RunArguments(IEnumerable<string> args)
    {
        try
        {
            var arguments = CommandLineArguments.Parse(args);
            if (arguments.ShowHelp) return await PrintText(HelpText.Usage);
            if (arguments.ShowVersion) return await PrintText($"jtq {GetVersion()}\n");

            return await RunExpression(arguments);
        }
        catch (JtqException exception)
        {
            await output.FlushAsync();
            PrintError(exception.Message);
            return exception.ExitCode;
        }
    }

    private async Task<ExitCode> RunExpression(CommandLineArguments arguments)
    {
        var runner = new ExpressionRunner(await ReadExpression(arguments), arguments.Variables);
        var writer = new ResultWriter(output, arguments.CompactOutput, arguments.RawOutput, arguments.StreamItems);

        // Results are flushed only before jtq waits for input, which keeps large inputs fast and live streams current.
        var values = arguments.NullInput
            ? AsyncEnumerable.Repeat("null", 1)
            : new InputReader(openInput, output.FlushAsync).ReadValues(arguments.InputFiles);

        if (arguments.Slurp && !arguments.NullInput)
        {
            writer.Write(await runner.EvaluateAll(values));
        }
        else
        {
            await EvaluateEach(values, runner, writer);
        }

        await output.FlushAsync();

        if (_hasEvaluationFailed) return ExitCode.EvaluationFailed;
        return arguments.ExitStatus ? GetResultStatus(writer.LastResult) : ExitCode.Success;
    }

    /// <summary>Evaluates every value, even after a failure.</summary>
    private async Task EvaluateEach(IAsyncEnumerable<string> values, ExpressionRunner runner, ResultWriter writer)
    {
        await foreach (var value in values)
        {
            try
            {
                writer.Write(runner.Evaluate(value));
            }
            catch (JtqException exception)
            {
                await output.FlushAsync();
                PrintError(exception.Message);
                _hasEvaluationFailed = true;
            }
        }
    }

    private static async Task<string> ReadExpression(CommandLineArguments arguments)
    {
        if (arguments.Expression is not null) return arguments.Expression;

        try
        {
            return await File.ReadAllTextAsync(arguments.ExpressionFile!);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new JtqException(ExitCode.InvalidInput, $"cannot read the expression: {exception.Message}", exception);
        }
    }

    private static ExitCode GetResultStatus(JToken? lastResult) => lastResult?.Type switch
    {
        null => ExitCode.NoResult,
        JTokenType.Null => ExitCode.FalseOrNullResult,
        JTokenType.Boolean when !(bool)lastResult => ExitCode.FalseOrNullResult,
        _ => ExitCode.Success,
    };

    private async Task<ExitCode> PrintText(string text)
    {
        await output.WriteAsync(text.ReplaceLineEndings("\n"));
        await output.FlushAsync();
        return ExitCode.Success;
    }

    /// <summary>Prints one line, with control characters escaped because messages can quote untrusted input.</summary>
    private void PrintError(string message)
    {
        var line = ControlCharacter().Replace(message.ReplaceLineEndings(" "), match => $"\\u{(int)match.Value[0]:x4}");
        error.WriteLine($"jtq: error: {line}");
    }

    private static string GetVersion()
    {
        var assembly = typeof(JtqCommand).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        return version.Split('+')[0];
    }

    [GeneratedRegex(@"\p{Cc}")]
    private static partial Regex ControlCharacter();
}
