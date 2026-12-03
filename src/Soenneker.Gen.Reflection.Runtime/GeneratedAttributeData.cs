using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Soenneker.Gen.Reflection;

/// <summary>Declared attribute metadata captured at compilation, without instantiating the attribute.</summary>
public sealed class GeneratedAttributeData
{
    public Type AttributeType { get; }
    public IReadOnlyList<Type> ConstructorParameterTypes { get; }
    public IReadOnlyList<object?> ConstructorArguments { get; }
    public IReadOnlyDictionary<string, object?> NamedArguments { get; }

    public GeneratedAttributeData(Type attributeType, Type[] parameterTypes, object?[] arguments, IDictionary<string, object?> namedArguments)
    {
        AttributeType = attributeType;
        ConstructorParameterTypes = Array.AsReadOnly(parameterTypes);
        ConstructorArguments = Array.AsReadOnly(arguments);
        NamedArguments = new ReadOnlyDictionary<string, object?>(namedArguments);
    }
}
