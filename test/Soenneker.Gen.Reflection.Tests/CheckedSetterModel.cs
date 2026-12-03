using System;

namespace Soenneker.Gen.Reflection.Tests;

public struct CheckedSetterModel
{
    public int? Count { get; set; }
    public string? Name { get; set; }
    public Action? Callback;
    public int[,][]? Matrix;
    public string[][]? Rows { get; set; }
    public int ReadOnly => 1;
}
