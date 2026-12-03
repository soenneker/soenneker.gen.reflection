namespace Soenneker.Gen.Reflection.Tests;

public sealed class FieldSelectionModel : FieldSelectionBase
{
    public const string Second = "derived";
    [System.ThreadStatic]
    public static int ThreadCount;
    public static string? State;
    private static long _timestamp = 12;
    public new long Shadow;
    public int Count { get; set; }
    public long Timestamp => _timestamp;
    public int Case;
    public int CASE;
    public object? Value;
}
