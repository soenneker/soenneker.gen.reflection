using System;

namespace Soenneker.Gen.Reflection.Tests;

[AttributeUsage(AttributeTargets.Class)]
internal sealed class PlanMarkerAttribute : Attribute
{
    public PlanMarkerAttribute(Type model, params int[] values) { }
    public DayOfWeek Day { get; set; }
}
