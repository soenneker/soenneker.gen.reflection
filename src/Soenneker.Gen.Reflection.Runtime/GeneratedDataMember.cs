using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Describes a declared field or property and provides direct access when supported.</summary>
public class GeneratedDataMember : GeneratedDeclaration
{
    public string Name { get; }
    private readonly GeneratedTypeTraits? _valueTypeTraits;

    /// <summary>CLR categories of the field or property type, emitted as a constant for generated members.</summary>
    public GeneratedTypeTraits ValueTypeTraits
    {
        get => _valueTypeTraits ?? GeneratedTypePlan.ReadTraits(ValueType);
        init => _valueTypeTraits = value;
    }

    /// <summary>The open definition of the declared member type when captured by the compiler.</summary>
    public Type? GenericTypeDefinition { get; init; }

    /// <summary>Visits the single generic argument of the declared member type when available.</summary>
    public virtual bool TryVisitGenericArguments<TResult>(IGeneratedTypeVisitor<TResult> visitor, out TResult result)
    {
        result = default!;
        return false;
    }

    /// <summary>Visits the two generic arguments in CLR order of the declared member type when available.</summary>
    public virtual bool TryVisitGenericArguments<TResult>(IGeneratedTypePairVisitor<TResult> visitor, out TResult result)
    {
        result = default!;
        return false;
    }

    public Type ValueType { get; }
    public MemberTypes Kind { get; }
    /// <summary>True for a field emitted with the CLR literal flag.</summary>
    public bool IsLiteral { get; init; }
    /// <summary>True for a field emitted with the CLR init-only flag.</summary>
    public bool IsInitOnly { get; init; }
    public bool IsStatic { get; }
    public Func<object?, object?>? Getter { get; }
    public Action<object?, object?>? Setter { get; }

    /// <summary>Reads a public static property with PropertyInfo.GetValue exception semantics.</summary>
    public Func<object?>? StaticPropertyGetter { get; init; }

    /// <summary>Reads a public instance property with PropertyInfo.GetValue target and exception semantics.</summary>
    public Func<object?, object?>? InstancePropertyGetter { get; init; }

    /// <summary>Assigns a compatible value and returns true. An incompatible value leaves the member untouched.
    /// Null clears reference and nullable types. Missing writable accessors have no checked setter.</summary>
    public Func<object?, object?, bool>? CheckedSetter { get; init; }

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
