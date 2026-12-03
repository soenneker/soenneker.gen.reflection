using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Soenneker.Gen.Reflection;

/// <summary>Declared attribute metadata captured at compilation, without instantiating the attribute.</summary>
public sealed class GeneratedAttributeData
{
    private static readonly IReadOnlyDictionary<string, object?> EmptyNamedArguments =
        new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>());
    private readonly Func<Attribute>? _create;
    public bool CanCreateInstance => _create != null;

    /// <summary>Constructs a fresh attribute and applies its named arguments using generated code.</summary>
    public Attribute CreateInstance() => _create != null ? _create() : throw new NotSupportedException("No compiled constructor is available for this attribute.");

    public Type AttributeType { get; }
    public IReadOnlyList<Type> ConstructorParameterTypes { get; }
    public IReadOnlyList<object?> ConstructorArguments { get; }
    public IReadOnlyDictionary<string, object?> NamedArguments { get; }

    public GeneratedAttributeData(Type attributeType, Type[] parameterTypes, object?[] arguments, IDictionary<string, object?> namedArguments)
        : this(attributeType, parameterTypes, arguments, namedArguments, null) { }

    public GeneratedAttributeData(Type attributeType, Type[] parameterTypes, object?[] arguments, IDictionary<string, object?>? namedArguments, Func<Attribute>? create)
    {
        AttributeType = attributeType;
        _create = create;
        ConstructorParameterTypes = parameterTypes.Length == 0 ? Type.EmptyTypes : Array.AsReadOnly(parameterTypes);
        ConstructorArguments = arguments.Length == 0 ? Array.Empty<object?>() : Array.AsReadOnly(arguments);
        NamedArguments = namedArguments == null ? EmptyNamedArguments : new ReadOnlyDictionary<string, object?>(namedArguments);
    }
}
