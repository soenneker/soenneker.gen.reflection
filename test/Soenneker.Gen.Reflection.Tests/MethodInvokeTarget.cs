using System;

namespace Soenneker.Gen.Reflection.Tests;

internal class MethodInvokeTarget
{
    public virtual int ReadValue() => 1;
    public void Fail() => throw new FormatException();
    public string Choose(string? text) => text ?? "null";
    [return: RepeatableMarker(27)]
    public string Choose(int number) => number.ToString();
}
