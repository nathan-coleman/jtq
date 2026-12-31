namespace Jtq;

internal enum ExitCode
{
    Success = 0,

    /// <summary>With --exit-status, the last result was false or null.</summary>
    FalseOrNullResult = 1,

    /// <summary>Incorrect usage, an unreadable file, or invalid JSON.</summary>
    InvalidInput = 2,

    /// <summary>The expression has a syntax error.</summary>
    InvalidExpression = 3,

    /// <summary>With --exit-status, nothing was printed.</summary>
    NoResult = 4,

    /// <summary>The expression failed while running against an input value.</summary>
    EvaluationFailed = 5,
}
