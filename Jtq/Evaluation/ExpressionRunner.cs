using Jsonata.Net.Native;
using Jsonata.Net.Native.Json;

namespace Jtq.Evaluation;

/// <summary>Compiles one expression and evaluates it against any number of input values.</summary>
internal sealed class ExpressionRunner
{
    private readonly JsonataQuery _query;
    private readonly JObject _variables;

    /// <param name="expression">The JSONata expression.</param>
    /// <param name="variables">The JSON text of each bound variable, by name.</param>
    public ExpressionRunner(string expression, IReadOnlyDictionary<string, string> variables)
    {
        _query = Compile(expression);
        _variables = ParseVariables(variables);
    }

    public JToken Evaluate(string json) => Evaluate(ParseInput(json));

    /// <summary>Evaluates the expression once, against an array of every value.</summary>
    public async Task<JToken> EvaluateAll(IAsyncEnumerable<string> values)
    {
        var array = new JArray();
        await foreach (var json in values)
        {
            array.Add(ParseInput(json));
        }

        return Evaluate(array);
    }

    // The engine reports some failures, such as unreadable numbers, with exceptions of its own or of the runtime.
    private JToken Evaluate(JToken input)
    {
        try
        {
            return _query.Eval(input, _variables);
        }
        catch (Exception exception)
        {
            throw new JtqException(ExitCode.EvaluationFailed, exception.Message, exception);
        }
    }

    private static JToken ParseInput(string json)
    {
        try
        {
            return ParseJson(json);
        }
        catch (Exception exception)
        {
            throw new JtqException(ExitCode.EvaluationFailed, exception.Message, exception);
        }
    }

    private static JsonataQuery Compile(string expression)
    {
        try
        {
            return new JsonataQuery(expression);
        }
        catch (Exception exception)
        {
            throw new JtqException(ExitCode.InvalidExpression, exception.Message, exception);
        }
    }

    private static JObject ParseVariables(IReadOnlyDictionary<string, string> variables)
    {
        var parsedVariables = new JObject();
        foreach (var (name, json) in variables)
        {
            try
            {
                parsedVariables.Set(name, ParseJson(json));
            }
            catch (Exception exception) when (exception is JsonParseException or JsonataException)
            {
                throw new JtqException(ExitCode.InvalidInput, $"cannot use the value of ${name}: {exception.Message}", exception);
            }
        }

        return parsedVariables;
    }

    private static JToken ParseJson(string json) => JToken.Parse(json, ParseSettings.GetStrict());
}
