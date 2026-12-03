namespace Soenneker.Gen.Reflection.Tests;

internal sealed class InferredConstructorModel
{
    public long Number { get; }
    public InferredConstructorModel() { }
    public InferredConstructorModel(long number) => Number = number;
}
