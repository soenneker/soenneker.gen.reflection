namespace Soenneker.Gen.Reflection.Tests;

internal class VirtualGetterProbe
{
    public virtual int Count { get; set; }
    public virtual string Label => "base";
}
