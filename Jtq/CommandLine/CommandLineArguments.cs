using System.Text.Json;

namespace Jtq.CommandLine;

internal sealed class CommandLineArguments
{
    private readonly List<string> _positionalArguments = [];
    private readonly Dictionary<string, string> _variables = [];

    private CommandLineArguments()
    {
    }

    /// <summary>The expression text. Null when it comes from <see cref="ExpressionFile"/>.</summary>
    public string? Expression { get; private set; }

    public string? ExpressionFile { get; private set; }

    public IReadOnlyList<string> InputFiles { get; private set; } = [];

    /// <summary>The JSON text of each bound variable, by name.</summary>
    public IReadOnlyDictionary<string, string> Variables => _variables;

    public bool NullInput { get; private set; }

    public bool Slurp { get; private set; }

    public bool CompactOutput { get; private set; }

    public bool RawOutput { get; private set; }

    public bool StreamItems { get; private set; }

    public bool ExitStatus { get; private set; }

    public bool ShowHelp { get; private set; }

    public bool ShowVersion { get; private set; }

    public static CommandLineArguments Parse(IEnumerable<string> args)
    {
        var arguments = new CommandLineArguments();
        var remaining = new Queue<string>(args);

        while (remaining.TryDequeue(out var argument))
        {
            if (argument == "--")
            {
                arguments._positionalArguments.AddRange(remaining);
                break;
            }

            if (argument.StartsWith("--"))
            {
                arguments.ApplyOption(argument, remaining);
            }
            else if (argument.StartsWith('-') && argument.Length > 1)
            {
                foreach (var flag in argument[1..])
                {
                    arguments.ApplyOption($"-{flag}", remaining);
                }
            }
            else
            {
                arguments._positionalArguments.Add(argument);
            }

            if (arguments.ShowHelp || arguments.ShowVersion) return arguments;
        }

        arguments.AssignPositionalArguments();
        return arguments;
    }

    private void ApplyOption(string option, Queue<string> remaining)
    {
        switch (option)
        {
            case "-n" or "--null-input":
                NullInput = true;
                break;
            case "-s" or "--slurp":
                Slurp = true;
                break;
            case "-c" or "--compact-output":
                CompactOutput = true;
                break;
            case "-r" or "--raw-output":
                RawOutput = true;
                break;
            case "--stream-items":
                StreamItems = true;
                break;
            case "-e" or "--exit-status":
                ExitStatus = true;
                break;
            case "-f" or "--from-file":
                ExpressionFile = TakeValue(option, "a file", remaining);
                break;
            case "--arg":
                _variables[TakeValue(option, "a name", remaining)] =
                    JsonSerializer.Serialize(TakeValue(option, "a value", remaining));
                break;
            case "--argjson":
                var name = TakeValue(option, "a name", remaining);
                _variables[name] = ValidateJson(name, TakeValue(option, "a JSON value", remaining));
                break;
            case "-h" or "--help":
                ShowHelp = true;
                break;
            case "-V" or "--version":
                ShowVersion = true;
                break;
            default:
                throw CreateUsageException($"unknown option {option}. Put -- before an expression that starts with a dash");
        }
    }

    private void AssignPositionalArguments()
    {
        if (ExpressionFile is not null)
        {
            InputFiles = _positionalArguments;
            return;
        }

        if (_positionalArguments.Count == 0) throw CreateUsageException("no expression was given");

        Expression = _positionalArguments[0];
        InputFiles = _positionalArguments[1..];
    }

    private static string TakeValue(string option, string description, Queue<string> remaining) =>
        remaining.TryDequeue(out var value) ? value : throw CreateUsageException($"{option} needs {description}");

    private static string ValidateJson(string name, string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = JsonLimits.MaxDepth });
            return json;
        }
        catch (JsonException exception)
        {
            throw CreateUsageException($"cannot read the --argjson value for {name}: {exception.GetReason()}", exception);
        }
    }

    private static JtqException CreateUsageException(string message, Exception? innerException = null) =>
        new(ExitCode.InvalidInput, $"{message}. Run jtq --help for usage", innerException);
}
