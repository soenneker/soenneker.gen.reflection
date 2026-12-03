using System;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class InvokeConstructorModel
{
    public string Text { get; }
    public InvokeConstructorModel() => Text = "empty";
    [RepeatableMarker(8)]
    public InvokeConstructorModel([RepeatableMarker(9)] int value) => Text = value.ToString();
    public InvokeConstructorModel(string text) => Text = text ?? throw new FormatException();
    [RepeatableMarker(10)]
    private InvokeConstructorModel(long value) => Text = value.ToString();
    public InvokeConstructorModel(bool fail) => throw new FormatException();
}
