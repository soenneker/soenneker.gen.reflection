namespace Soenneker.Gen.Reflection.Tests;

public struct IndexedStruct
{
    public int Value { get; private set; }

    public int this[int offset]
    {
        set => Value = value + offset;
    }
}
