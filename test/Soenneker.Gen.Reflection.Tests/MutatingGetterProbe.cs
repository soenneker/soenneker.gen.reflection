namespace Soenneker.Gen.Reflection.Tests;

internal struct MutatingGetterProbe
{
    private int _count;
    public int Value { get => _count; set => _count = value; }
    public int Next => ++_count;
}
