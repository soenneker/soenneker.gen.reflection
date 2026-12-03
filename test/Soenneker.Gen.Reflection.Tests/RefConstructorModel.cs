namespace Soenneker.Gen.Reflection.Tests;

internal sealed class RefConstructorModel
{
    public RefConstructorModel(ref int number) => number++;
}
