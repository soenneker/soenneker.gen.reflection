namespace Soenneker.Gen.Reflection.Tests;

internal sealed class DerivedGetterProbe : VirtualGetterProbe
{
    public override int Count { get => base.Count; set => base.Count = value + 1; }
    public override string Label => "derived";
}
