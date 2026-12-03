using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection.Tests;

internal static class TypeFlowHelper<T>
{
    public static Type Select<U>(bool first, Type alternative)
    {
        if (first) return Forward(typeof(GenericBaseOuter<T>.Inner<U>[]));
        return Forward(alternative);
    }

    public static Type Forward(Type candidate)
    {
        var copied = candidate;
        return copied;
    }

    public static Type Recursive<U>(int depth) => depth == 0 ? typeof(List<U>) : Recursive<U>(depth - 1);
}
