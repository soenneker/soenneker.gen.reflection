using System;
using System.ComponentModel;

namespace Soenneker.Gen.Reflection.Tests;

[RepeatableMarker(1), Description("base"), ObsoleteTestMarker]
public class AttributeBaseModel
{
    public const string Label = "base";
    public const decimal Price = 1.25M;
    public static readonly int Limit = 9;

    [RepeatableMarker(2), Description("base method")]
    public virtual int Read() => 1;

    [RepeatableMarker(3)]
    public virtual int Count => 1;

    [RepeatableMarker(4)]
    public virtual event Action? Changed { add { } remove { } }
}
