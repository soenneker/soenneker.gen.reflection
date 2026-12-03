using System;

namespace Soenneker.Gen.Reflection.Tests;

[AttributeUsage(AttributeTargets.All)]
internal sealed class PlanMarkerAttribute : Attribute
{
    public PlanMarkerAttribute(Type model, params int[] values) => Values = values;
    public int[] Values { get; }
    public DayOfWeek Day { get; set; }
}
