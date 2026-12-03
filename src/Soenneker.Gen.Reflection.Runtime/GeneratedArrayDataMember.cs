using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Describes the array declared by a field or property, including jagged and multidimensional arrays.</summary>
public sealed class GeneratedArrayDataMember : GeneratedDataMember
{
    /// <summary>The type one indexing operation returns.</summary>
    public Type ElementType { get; }
    /// <summary>The rank of the outer array.</summary>
    public int Rank { get; }
    /// <summary>True for a single-dimensional, zero-based vector.</summary>
    public bool IsSZArray { get; }
    /// <summary>The first non-array type reached by following element types.</summary>
    public Type InnermostElementType { get; }
    /// <summary>CLR categories of the innermost element as determined at compilation.</summary>
    public GeneratedTypeTraits InnermostElementTraits { get; }

    public GeneratedArrayDataMember(Type elementType, int rank, bool isSZArray, Type innermostElementType,
        GeneratedTypeTraits innermostElementTraits, string name, Type valueType, MemberTypes kind, bool isStatic,
        Func<object?, object?>? getter, Action<object?, object?>? setter)
        : base(name, valueType, kind, isStatic, getter, setter)
    {
        ElementType = elementType;
        Rank = rank;
        IsSZArray = isSZArray;
        InnermostElementType = innermostElementType;
        InnermostElementTraits = innermostElementTraits;
    }
}
