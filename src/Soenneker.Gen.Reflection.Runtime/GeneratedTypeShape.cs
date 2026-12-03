using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection;

/// <summary>Type relationships captured by the compiler. Generic arguments belong to the type and its enclosing types in CLR order.</summary>
public sealed class GeneratedTypeShape
{
    public Type? BaseType { get; }
    public Type? ElementType { get; }
    public int ArrayRank { get; }
    public Type? NullableUnderlyingType { get; }
    public Type? GenericTypeDefinition { get; }
    public IReadOnlyList<Type> GenericArguments { get; }
    public IReadOnlyList<Type> Interfaces { get; }
    /// <summary>False if an implemented interface could not be referenced from the emitting assembly.</summary>
    public bool HasCompleteInterfaces { get; }

    public GeneratedTypeShape(Type? baseType, Type? elementType, int arrayRank, Type? nullableUnderlyingType, Type? genericTypeDefinition,
        Type[] genericArguments, Type[] interfaces, bool hasCompleteInterfaces)
    {
        BaseType = baseType;
        ElementType = elementType;
        ArrayRank = arrayRank;
        NullableUnderlyingType = nullableUnderlyingType;
        GenericTypeDefinition = genericTypeDefinition;
        GenericArguments = Array.AsReadOnly(genericArguments);
        Interfaces = Array.AsReadOnly(interfaces);
        HasCompleteInterfaces = hasCompleteInterfaces;
    }
}
