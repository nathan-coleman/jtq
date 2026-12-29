using Jsonata.Net.Native.Json;

namespace Jtq.Output;

/// <summary>Prints results exactly as the engine formats them.</summary>
internal sealed class ResultWriter(TextWriter output, bool compact, bool raw, bool streamItems)
{
    /// <summary>The last result printed, or null when nothing has been printed.</summary>
    public JToken? LastResult { get; private set; }

    public void Write(JToken result)
    {
        if (streamItems && result is JArray array)
        {
            foreach (var item in array.ChildrenTokens)
            {
                WriteValue(item);
            }

            return;
        }

        WriteValue(result);
    }

    private void WriteValue(JToken value)
    {
        if (value.Type == JTokenType.Undefined) return;

        output.Write(raw && value.Type == JTokenType.String ? (string)value : FormatJson(value));
        output.Write('\n');
        LastResult = value;
    }

    private string FormatJson(JToken value) => compact ? value.ToFlatString() : value.ToIndentedString();
}
