using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class MemberArgumentModel
{
    public List<int?> Items { get; } = [];
    public readonly Dictionary<Guid, string> Map = [];
    public GenericBaseOuter<int>.Inner<string>? Nested { get; set; }
    public Tuple<int, string, Guid>? Triple { get; set; }
    public int Count => Items.Count;
}
