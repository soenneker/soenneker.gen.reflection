namespace Soenneker.Gen.Reflection.Tests;

public struct ExplicitDefaultModel
{
    public int Number { get; }
    public ExplicitDefaultModel() => Number = 42;
}
