using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection;

/// <summary>A declared indexed property with its compiled public getter and setter. The setter takes the assigned value last.</summary>
public sealed class GeneratedIndexer : GeneratedDeclaration
{
    public string Name { get; }
    public Type ValueType { get; }
    public IReadOnlyList<Type> ParameterTypes { get; }
    public GeneratedCall? Getter { get; }
    public GeneratedCall? Setter { get; }

    public GeneratedIndexer(string name, Type valueType, GeneratedCall? getter, GeneratedCall? setter)
    {
        Name = name;
        ValueType = valueType;
        Getter = getter;
        Setter = setter;
        if (getter != null)
        {
            ParameterTypes = getter.ParameterTypes;
            return;
        }
        if (setter == null)
            throw new ArgumentException("An indexed property requires an accessor.");

        var indices = new Type[setter.ParameterTypes.Count - 1];
        for (int i = 0; i < indices.Length; i++)
            indices[i] = setter.ParameterTypes[i];
        ParameterTypes = Array.AsReadOnly(indices);
    }
}
