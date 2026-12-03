namespace Soenneker.Gen.Reflection.Tests;

internal sealed class DerivedBindingModel : DelegateBindingModel
{
    public new int Add(int value) => value + 100;
}
