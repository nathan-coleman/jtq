using Jtq.CommandLine;

namespace Jtq.Tests;

public class CommandLineArgumentsTests
{
    [Fact]
    public void Accepts_options_before_between_and_after_positional_arguments()
    {
        var arguments = CommandLineArguments.Parse(["-r", "a.b", "--arg", "x", "1", "one.json", "-c", "two.json"]);

        Assert.Equal("a.b", arguments.Expression);
        Assert.Equal(["one.json", "two.json"], arguments.InputFiles);
        Assert.True(arguments.RawOutput);
        Assert.True(arguments.CompactOutput);
        Assert.Equal("\"1\"", arguments.Variables["x"]);
    }

    [Fact]
    public void Combines_short_flags()
    {
        var arguments = CommandLineArguments.Parse(["-nrcf", "expression.jsonata", "input.json"]);

        Assert.True(arguments.NullInput);
        Assert.True(arguments.RawOutput);
        Assert.True(arguments.CompactOutput);
        Assert.Equal("expression.jsonata", arguments.ExpressionFile);
        Assert.Null(arguments.Expression);
        Assert.Equal(["input.json"], arguments.InputFiles);
    }

    [Fact]
    public void Treats_everything_after_two_dashes_as_positional()
    {
        var arguments = CommandLineArguments.Parse(["--", "-a", "-r"]);

        Assert.Equal("-a", arguments.Expression);
        Assert.Equal(["-r"], arguments.InputFiles);
    }

    [Theory]
    [InlineData("no expression")]
    [InlineData("unknown option --nope", "--nope", "a")]
    [InlineData("unknown option -x", "-rx", "a")]
    [InlineData("--arg needs a value", "a", "--arg", "x")]
    [InlineData("--from-file needs a file", "--from-file")]
    [InlineData("--argjson value for x: 'n' is an invalid", "a", "--argjson", "x", "{n")]
    public void Rejects_incorrect_usage(string expectedMessage, params string[] args)
    {
        var exception = Assert.Throws<JtqException>(() => CommandLineArguments.Parse(args));

        Assert.Equal(ExitCode.InvalidInput, exception.ExitCode);
        Assert.Contains(expectedMessage, exception.Message);
    }
}
