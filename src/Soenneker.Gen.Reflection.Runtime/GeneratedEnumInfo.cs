using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection;

/// <summary>Compiled enum constants and exact-name and exact-value lookup.</summary>
public sealed class GeneratedEnumInfo<T> : IGeneratedEnum where T : struct, Enum
{
    private readonly Func<string, int> _nameIndex;
    private readonly Func<T, int> _valueIndex;
    public Type UnderlyingType { get; }
    public bool IsFlags { get; }
    public IReadOnlyList<string> Names { get; }
    public IReadOnlyList<T> Values { get; }

    public GeneratedEnumInfo(Type underlyingType, bool isFlags, string[] names, T[] values, Func<string, int> nameIndex, Func<T, int> valueIndex)
    {
        UnderlyingType = underlyingType;
        IsFlags = isFlags;
        Names = Array.AsReadOnly(names);
        Values = Array.AsReadOnly(values);
        _nameIndex = nameIndex;
        _valueIndex = valueIndex;
    }

    public object GetValue(int index) => Values[index];

    /// <summary>Finds a declared name for an exact value, preferring the first declaration among aliases.</summary>
    public string? GetName(T value)
    {
        int index = _valueIndex(value);
        return index >= 0 ? Names[index] : null;
    }

    /// <summary>Looks up a case-sensitive declared name.</summary>
    public bool TryGetValue(string name, out T value)
    {
        int i = _nameIndex(name);
        value = i >= 0 ? Values[i] : default;
        return i >= 0;
    }
}
