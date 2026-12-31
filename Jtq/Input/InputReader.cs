using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;

namespace Jtq.Input;

/// <summary>Reads JSON values one at a time, each as soon as it is complete.</summary>
/// <param name="openStandardInput">Opens stdin. Called only when there are no files to read.</param>
/// <param name="beforeRead">Called before each read, because a read can wait for a long time.</param>
internal sealed class InputReader(Func<Stream> openStandardInput, Func<Task> beforeRead)
{
    /// <summary>Yields the text of each JSON value in the files, or in stdin when there are no files.</summary>
    public async IAsyncEnumerable<string> ReadValues(IReadOnlyList<string> files)
    {
        if (files.Count == 0)
        {
            await foreach (var value in ReadSource(openStandardInput, "stdin")) yield return value;
        }

        foreach (var file in files)
        {
            await foreach (var value in ReadSource(() => File.OpenRead(file), file)) yield return value;
        }
    }

    private async IAsyncEnumerable<string> ReadSource(Func<Stream> open, string sourceName)
    {
        await using var stream = Open(open, sourceName);
        var splitter = new JsonValueSplitter(stream);

        while (!splitter.HasEnded)
        {
            await beforeRead();
            await Read(splitter, sourceName);

            while (TryTakeValue(splitter, sourceName, out var value)) yield return value;
        }
    }

    private static Stream Open(Func<Stream> open, string sourceName)
    {
        try
        {
            return open();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw CreateReadException(sourceName, exception);
        }
    }

    private static async Task Read(JsonValueSplitter splitter, string sourceName)
    {
        try
        {
            await splitter.ReadStream();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw CreateReadException(sourceName, exception);
        }
    }

    private static bool TryTakeValue(JsonValueSplitter splitter, string sourceName, [NotNullWhen(true)] out string? value)
    {
        try
        {
            return splitter.TryTakeValue(out value);
        }
        catch (JsonException exception)
        {
            var message = $"invalid JSON in {sourceName} on line {exception.LineNumber + 1}: {exception.GetReason()}";
            throw new JtqException(ExitCode.InvalidInput, message, exception);
        }
        catch (DecoderFallbackException exception)
        {
            throw new JtqException(ExitCode.InvalidInput, $"{sourceName} is not valid UTF-8", exception);
        }
    }

    private static JtqException CreateReadException(string sourceName, Exception exception) =>
        new(ExitCode.InvalidInput, $"cannot read {sourceName}: {exception.Message}", exception);
}
