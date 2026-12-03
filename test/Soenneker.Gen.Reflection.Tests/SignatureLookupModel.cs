using System;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class SignatureLookupModel(string text)
{
    public int IndexOf(string value) => text.IndexOf(value, StringComparison.Ordinal);
    public int IndexOf(string value, StringComparison comparison) => text.IndexOf(value, comparison);
    public int IndexOf(string value, int start, int count) => text.IndexOf(value, start, count, StringComparison.Ordinal);
    public int IndexOf(string value, int start, int count, StringComparison comparison) => text.IndexOf(value, start, count, comparison);
}
