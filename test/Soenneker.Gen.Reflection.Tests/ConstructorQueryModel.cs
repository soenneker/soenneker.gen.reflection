using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class ConstructorQueryModel
{
    public ConstructorQueryModel(Func<string> factory, List<int> items) { }
    public ConstructorQueryModel(ref List<int> items) { }
    public ConstructorQueryModel(IEnumerable<int> items) { }
    public ConstructorQueryModel(IEnumerable<string> items) { }
    private ConstructorQueryModel(IDictionary<int, string> items) { }
}
