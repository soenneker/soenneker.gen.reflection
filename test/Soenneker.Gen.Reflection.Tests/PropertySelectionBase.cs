namespace Soenneker.Gen.Reflection.Tests;

public class PropertySelectionBase<T>
{
    public T Value { get; set; } = default!;
    public int Hidden => 1;
    public virtual object Description => "base";
    public virtual int Count => 1;
    public int this[int index] => index;
    public static int Static => 3;
    protected static int ProtectedStatic => 4;
    internal int Internal => 5;
    private int Private => 6;
}
