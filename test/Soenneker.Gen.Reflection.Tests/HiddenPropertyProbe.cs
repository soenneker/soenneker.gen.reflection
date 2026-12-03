namespace Soenneker.Gen.Reflection.Tests;

internal sealed class HiddenPropertyProbe : PropertyAccessProbe
{
    public new int Number { get; set; }
}
