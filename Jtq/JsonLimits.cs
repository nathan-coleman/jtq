namespace Jtq;

internal static class JsonLimits
{
    /// <summary>
    /// The deepest JSON nesting accepted. The engine crashes the process on very deep nesting instead of throwing.
    /// </summary>
    public const int MaxDepth = 256;
}
