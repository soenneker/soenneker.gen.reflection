using System;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class NamedLookupModel
{
    public int Value => 5;
    public ReadOnlySpan<int> Span => ReadOnlySpan<int>.Empty;
}
