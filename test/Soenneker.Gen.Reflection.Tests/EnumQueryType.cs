using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class EnumQueryType(Type type) : TypeDelegator(type)
{
    public override string[] GetEnumNames() => ["custom"];
}
