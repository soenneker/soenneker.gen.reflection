using System;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class GenericPrivateModel<T> where T : struct, IComparable<T>
{
    private T _value;
    private static T Last { get; set; }
    private GenericPrivateModel(T value) => _value = value;
    private T Swap(T next)
    {
        Last = _value;
        _value = next;
        return Last;
    }
}
