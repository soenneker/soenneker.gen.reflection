using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Describes a declared field or property and provides direct access when supported.</summary>
public sealed class GeneratedDataMember
{
    public string Name { get; }
    public Type ValueType { get; }
    public MemberTypes Kind { get; }
    public bool IsStatic { get; }
    public Func<object?, object?>? Getter { get; }
    public Action<object?, object?>? Setter { get; }

    public GeneratedDataMember(string name, Type valueType, MemberTypes kind, bool isStatic, Func<object?, object?>? getter, Action<object?, object?>? setter)
    {
        Name = name;
        ValueType = valueType;
        Kind = kind;
        IsStatic = isStatic;
        Getter = getter;
        Setter = setter;
    }
}
