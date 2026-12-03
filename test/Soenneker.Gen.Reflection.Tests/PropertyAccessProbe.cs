using System;

namespace Soenneker.Gen.Reflection.Tests;

internal class PropertyAccessProbe
{
    public int Number { get; set; }
    public int? Optional { get; set; }
    public static string? Text { get; set; }
    public int this[int x, string text]
    {
        get => Number + x + text.Length;
        set => Number = value - x - text.Length;
    }

    public string Throws
    {
        get => throw new FormatException();
        set => throw new InvalidOperationException();
    }
}
