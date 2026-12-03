namespace Soenneker.Gen.Reflection.Tests;

public class FieldSelectionBase
{
    public const string First = "base";
    public static int Total;
    protected static int Category = 5;
    internal int Internal = 6;
    private int _hidden = 7;
    public string? Text;
    public int Shadow;
    public int HiddenValue => _hidden;
}
