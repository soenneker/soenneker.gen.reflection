using System;
using System.ComponentModel;

namespace Soenneker.Gen.Reflection.Tests;

[RepeatableMarker(5), RepeatableMarker(6), Description("derived")]
public sealed class AttributeDerivedModel : AttributeBaseModel
{
    [RepeatableMarker(7)]
    public override int Read() => 2;
    public override int Count => 2;
    public override event Action? Changed { add { } remove { } }
}
