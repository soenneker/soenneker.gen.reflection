using System;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class OverloadedActivationModel
{
    public string Selected { get; }
    public OverloadedActivationModel(object value) => Selected = "object";
    public OverloadedActivationModel(string value) => Selected = "string";
    public OverloadedActivationModel(int value, string name)
    {
        if (value < 0) throw new FormatException();
        Selected = name;
    }
}
