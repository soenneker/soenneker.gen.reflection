using System;

namespace Soenneker.Gen.Reflection.Tests;

[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class RepeatableMarkerAttribute(int value) : Attribute
{
    public int Value { get; } = value;
}
