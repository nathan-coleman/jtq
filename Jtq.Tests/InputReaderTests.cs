using System.IO.Pipelines;
using System.Text;
using Jtq.Input;

namespace Jtq.Tests;

public class InputReaderTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" \n ")]
    [InlineData("{\"a\":1.10}\n{\"a\":2}\n", "{\"a\":1.10}", "{\"a\":2}")]
    [InlineData("\uFEFF1 null[2]", "1", "null", "[2]")]
    [InlineData(" [{\"é\": \"😀\\\"\"},\n [] ] \"a b\" -12.5e3 true", "[{\"é\": \"😀\\\"\"},\n [] ]", "\"a b\"", "-12.5e3", "true")]
    public async Task Splits_the_input_into_values(string input, params string[] expectedValues)
    {
        var bytes = Encoding.UTF8.GetBytes(input);

        Assert.Equal(expectedValues, await Read(new MemoryStream(bytes)));
        Assert.Equal(expectedValues, await Read(new OneByteStream(bytes)));
    }

    [Fact]
    public async Task Reads_a_value_larger_than_the_buffer()
    {
        var value = $"[\"{new string('a', 100_000)}\"]";

        Assert.Equal([value, "1"], await Read(new MemoryStream(Encoding.UTF8.GetBytes($"{value} 1"))));
    }

    [Fact]
    public async Task Yields_a_value_that_arrives_in_many_pieces_before_the_input_ends()
    {
        var pipe = new Pipe();
        await using var values = CreateReader(pipe.Reader.AsStream()).ReadValues([]).GetAsyncEnumerator();
        var next = values.MoveNextAsync().AsTask();

        foreach (var item in Enumerable.Range(1, 30))
        {
            await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes(item == 1 ? "[1" : $",\n{item}"));
            await Task.Delay(5);
        }

        await pipe.Writer.WriteAsync("]"u8.ToArray());

        Assert.True(await next.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.EndsWith("30]", values.Current);
    }

    [Theory]
    [InlineData("1\n{\"a\":}", "invalid JSON in stdin on line 2: '}' is an invalid start of a value")]
    [InlineData("1 [1,]", "invalid JSON in stdin on line 1: The JSON array contains a trailing comma at the end")]
    [InlineData("1 {", "invalid JSON in stdin on line 1: Expected depth to be zero at the end of the JSON payload")]
    [InlineData("1 \"\xFF\"", "stdin is not valid UTF-8")]
    public async Task Yields_the_values_before_invalid_input(string input, string expectedMessage)
    {
        await using var values = CreateReader(new MemoryStream(Encoding.Latin1.GetBytes(input)))
            .ReadValues([]).GetAsyncEnumerator();

        Assert.True(await values.MoveNextAsync());
        Assert.Equal("1", values.Current);

        var exception = await Assert.ThrowsAsync<JtqException>(async () => await values.MoveNextAsync());
        Assert.Equal(ExitCode.InvalidInput, exception.ExitCode);
        Assert.StartsWith(expectedMessage, exception.Message);
        Assert.DoesNotContain("LineNumber", exception.Message);
        Assert.DoesNotContain("reader options", exception.Message);
    }

    [Fact]
    public async Task Limits_the_nesting_depth()
    {
        Assert.Single(await Read(CreateNestedArrays(JsonLimits.MaxDepth)));
        await Assert.ThrowsAsync<JtqException>(() => Read(CreateNestedArrays(JsonLimits.MaxDepth + 1)));
    }

    [Fact]
    public async Task Reports_stdin_that_cannot_be_opened()
    {
        var reader = new InputReader(() => throw new IOException("Bad file descriptor"), () => Task.CompletedTask);

        var exception = await Assert.ThrowsAsync<JtqException>(async () => await reader.ReadValues([]).ToListAsync());

        Assert.Equal("cannot read stdin: Bad file descriptor", exception.Message);
    }

    private static InputReader CreateReader(Stream stream) => new(() => stream, () => Task.CompletedTask);

    private static async Task<List<string>> Read(Stream stream) => await CreateReader(stream).ReadValues([]).ToListAsync();

    private static MemoryStream CreateNestedArrays(int depth) =>
        new(Encoding.UTF8.GetBytes(new string('[', depth) + new string(']', depth)));

    /// <summary>Returns one byte per read, so that every value and character is divided between reads.</summary>
    private sealed class OneByteStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..1], cancellationToken);
    }
}
