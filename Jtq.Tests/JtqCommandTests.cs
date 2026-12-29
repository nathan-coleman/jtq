using Jsonata.Net.Native.Json;

namespace Jtq.Tests;

public class JtqCommandTests
{
    [Theory]
    [InlineData("""{"a":{"b":1}}""", "1\n", "a.b")]
    [InlineData("""{"a":1} {"a":2}""", "1\n2\n", "a")]
    [InlineData("1 2 3", "6\n", "-s", "$sum($)")]
    [InlineData("", "[]\n", "-s", "$")]
    [InlineData("not read", "2\n", "-n", "1 + 1")]
    [InlineData("not read", "\"hello world\"\n", "-n", "--arg", "who", "world", "\"hello \" & $who")]
    [InlineData("not read", "3\n", "-n", "--argjson", "list", "[1,2]", "$sum($list)")]
    [InlineData("""{"b":[1],"a":{}}""", "{\n  \"b\": [\n    1\n  ],\n  \"a\": {}\n}\n", "$")]
    [InlineData("""{"b":[1],"a":"é😀"}""", "{\"b\":[1],\"a\":\"é😀\"}\n", "-c", "$")]
    [InlineData("""{"n":["x","y"]}""", "[\"x\",\"y\"]\n", "-rc", "n")]
    [InlineData("""{"n":["x\ty",[1]]}""", "x\ty\n[1]\n", "-rc", "--stream-items", "n")]
    [InlineData("""{"n":[]}""", "", "--stream-items", "n")]
    [InlineData("""{"a":null}""", "null\n", "a")]
    [InlineData("""{"a":null}""", "", "missing")]
    public async Task Prints_results(string input, string expectedOutput, params string[] args)
    {
        var run = await CommandRun.Execute(input, args);

        Assert.Equal("", run.Error);
        Assert.Equal(expectedOutput, run.Output);
        Assert.Equal(ExitCode.Success, run.ExitCode);
    }

    [Fact]
    public async Task Prints_results_exactly_as_the_engine_formats_them()
    {
        const string json = """[12345678901234567890,1.10,-1.23456789,"\u0001\t"]""";

        var run = await CommandRun.Execute(json, "-c", "$");

        Assert.Equal($"{JToken.Parse(json).ToFlatString()}\n", run.Output);
    }

    [Theory]
    [InlineData("""{"a":true} {"a":false}""", "a", ExitCode.FalseOrNullResult)]
    [InlineData("""{"a":[false,1]}""", "a", ExitCode.Success)]
    [InlineData("""{"a":[1,false]}""", "a", ExitCode.FalseOrNullResult)]
    [InlineData("""{"a":[]}""", "a", ExitCode.NoResult)]
    [InlineData("""{"a":false} {"a":true}""", "a", ExitCode.Success)]
    [InlineData("""{"a":null}""", "a", ExitCode.FalseOrNullResult)]
    [InlineData("""{"a":0}""", "a", ExitCode.Success)]
    [InlineData("""{"a":1}""", "missing", ExitCode.NoResult)]
    public async Task Reports_the_last_result_with_exit_status(string input, string expression, object expectedExitCode)
    {
        var run = await CommandRun.Execute(input, "-e", "--stream-items", expression);

        Assert.Equal(expectedExitCode, run.ExitCode);
    }

    [Theory]
    [InlineData("{}", "a.(", ExitCode.InvalidExpression, "S0203")]
    [InlineData("{", "a", ExitCode.InvalidInput, "invalid JSON")]
    [InlineData("{}", "$error(\"one\\ntwo\")", ExitCode.EvaluationFailed, "D3137: one two")]
    [InlineData("\"\\u001b]0;title\\u0007\"", "$number($)", ExitCode.EvaluationFailed, "\\u001b]0;title\\u0007")]
    public async Task Prints_one_error_line(string input, string expression, object expectedExitCode, string expectedError)
    {
        var run = await CommandRun.Execute(input, "-e", expression);

        Assert.Equal(expectedExitCode, run.ExitCode);
        Assert.Equal("", run.Output);
        Assert.StartsWith("jtq: error: ", run.Error);
        Assert.Contains(expectedError, run.Error);
        Assert.Single(run.Error.TrimEnd().Split('\n'));
    }

    [Fact]
    public async Task Continues_after_an_evaluation_error()
    {
        var run = await CommandRun.Execute("""{"a":[1]} {"a":"x"} 1e999 {"a":[2]}""", "$sum(a)");

        Assert.Equal("1\n2\n", run.Output);
        Assert.Equal(2, run.Error.TrimEnd().Split('\n').Length);
        Assert.Equal(ExitCode.EvaluationFailed, run.ExitCode);
    }

    [Fact]
    public async Task Prints_the_results_before_invalid_json()
    {
        var run = await CommandRun.Execute("{\"a\":1}\n{\"a\":2}\n{oops", "a");

        Assert.Equal("1\n2\n", run.Output);
        Assert.Contains("on line 3", run.Error);
        Assert.Equal(ExitCode.InvalidInput, run.ExitCode);
    }

    [Fact]
    public async Task Fails_once_when_slurp_reads_a_value_the_engine_cannot_hold()
    {
        var run = await CommandRun.Execute("1 1e999 2 1e999", "-s", "$");

        Assert.Equal("", run.Output);
        Assert.Single(run.Error.TrimEnd().Split('\n'));
        Assert.Equal(ExitCode.EvaluationFailed, run.ExitCode);
    }

    [Fact]
    public async Task Reads_the_expression_and_input_from_files()
    {
        var directory = Directory.CreateTempSubdirectory("jtq-tests-");
        try
        {
            var expressionFile = Path.Combine(directory.FullName, "expression.jsonata");
            var inputFile = Path.Combine(directory.FullName, "input.json");
            await File.WriteAllTextAsync(expressionFile, "/* total */\n$sum(n)\n");
            await File.WriteAllTextAsync(inputFile, """{"n":[1,2]}""");

            var run = await CommandRun.Execute("not read", "-f", expressionFile, inputFile, inputFile);
            var missingInputRun = await CommandRun.Execute("", "$", Path.Combine(directory.FullName, "missing.json"));
            var missingExpressionRun = await CommandRun.Execute("", "-f", Path.Combine(directory.FullName, "missing.jsonata"));

            Assert.Equal("3\n3\n", run.Output);
            Assert.Equal(ExitCode.InvalidInput, missingInputRun.ExitCode);
            Assert.StartsWith("jtq: error: cannot read ", missingInputRun.Error);
            Assert.Equal(ExitCode.InvalidInput, missingExpressionRun.ExitCode);
            Assert.StartsWith("jtq: error: cannot read the expression", missingExpressionRun.Error);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("--help", "Usage:")]
    [InlineData("-V", "jtq ")]
    public async Task Prints_help_and_version_without_an_expression(string option, string expectedOutput)
    {
        var run = await CommandRun.Execute("", option);

        Assert.Contains(expectedOutput, run.Output);
        Assert.Equal(ExitCode.Success, run.ExitCode);
    }
}
