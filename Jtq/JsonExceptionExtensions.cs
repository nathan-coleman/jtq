using System.Text.Json;

namespace Jtq;

internal static class JsonExceptionExtensions
{
    /// <summary>Returns why the JSON is invalid, without the location or advice for .NET developers.</summary>
    public static string GetReason(this JsonException exception) => exception.Message
        .Split(" LineNumber: ")[0]
        .Replace(" which is not supported in this mode. Change the reader options.", "")
        .TrimEnd('.');
}
