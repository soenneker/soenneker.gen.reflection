namespace Soenneker.Gen.Reflection.Tests;

public struct MutablePropertyStruct
{
    public MutablePropertyStruct(int initial) => Value = initial;
    public int Value { get; set; }
    public int Advance(int count) => Value += count;
    public int Next => ++Value;
    public int this[int index]
    {
        get => Value + index;
        set => Value = value - index;
    }
}
