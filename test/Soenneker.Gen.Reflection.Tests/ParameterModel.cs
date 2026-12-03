using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class ParameterModel
{
    public ParameterModel(int count = 4) { }

    public void Defaults(int required, string? text = null, DayOfWeek day = DayOfWeek.Monday,
        decimal price = 3.25m, byte small = 255, double unbounded = double.PositiveInfinity,
        long wide = long.MinValue, DayOfWeek? optionalDay = DayOfWeek.Friday) { }

    public void Directions([In, Out] ref int value, in long limit, out string result) => result = value.ToString();
    public void MetadataDefaults([DefaultParameterValue(23)] int count, [DateTimeConstant(321)] DateTime time, [DecimalConstant(2, 128, 0, 0, 125)] decimal price) { }
    public void Optional([Optional] object missing, [Optional, DateTimeConstant(12000)] DateTime time) { }
}
