using System;
using System.Collections.Generic;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Compiled public members and call sites declared on one closed type.</summary>
public class GeneratedTypePlan : IGeneratedInheritedAttributeProvider
{
    public virtual IReadOnlyList<GeneratedAttributeData> InheritedAttributes => Attributes;
    /// <summary>Direct invoker for a closed delegate type whose signature can be represented with boxed arguments.</summary>
    public virtual GeneratedCall? DelegateInvoke => null;
    /// <summary>Tests whether the value can be assigned to this type, including interface variance and nullable boxing.</summary>
    public virtual bool IsInstanceOfType(object? value) => Type.IsInstanceOfType(value);

    /// <summary>Allocates a zero-based, one-dimensional array with this element type.</summary>
    public virtual Array CreateArray(int length) => Array.CreateInstance(Type, length);

    /// <summary>CLR type categories for the selected type. Generated plans embed this mask as a constant.</summary>
    public virtual GeneratedTypeTraits Traits
    {
        get
        {
            var flags = GeneratedTypeTraits.None;
            if (Type.IsClass) flags |= GeneratedTypeTraits.Class;
            if (Type.IsInterface) flags |= GeneratedTypeTraits.Interface;
            if (Type.IsValueType) flags |= GeneratedTypeTraits.ValueType;
            if (Type.IsEnum) flags |= GeneratedTypeTraits.Enum;
            if (Type.IsAbstract) flags |= GeneratedTypeTraits.Abstract;
            if (Type.IsSealed) flags |= GeneratedTypeTraits.Sealed;
            if (Type.IsPrimitive) flags |= GeneratedTypeTraits.Primitive;
            if (Type.IsArray) flags |= GeneratedTypeTraits.Array;
            if (Type.IsConstructedGenericType) flags |= GeneratedTypeTraits.ConstructedGenericType;
            return flags;
        }
    }

    public virtual TypeCode TypeCode => Type.GetTypeCode(Type);
    public virtual GeneratedTypeShape? Shape => null;
    public virtual IGeneratedEnum? EnumInfo => null;
    public virtual GeneratedNonPublicMembers NonPublic { get; }
    public virtual IReadOnlyList<GeneratedAttributeData> Attributes { get; }
    public virtual IReadOnlyList<GeneratedIndexer> Indexers { get; }
    public virtual IReadOnlyList<GeneratedEvent> Events { get; }
    public Type Type { get; }
    public virtual IReadOnlyList<GeneratedDataMember> Members { get; }
    /// <summary>Returns all representable ordinary and indexed properties selected by the binding flags.
    /// A false result signals that a complete selection requires runtime metadata.</summary>
    public virtual bool TryGetProperties(BindingFlags flags, out IReadOnlyList<GeneratedProperty> properties)
    {
        properties = Array.Empty<GeneratedProperty>();
        return false;
    }

    public bool TryGetProperty(string name, BindingFlags flags, out GeneratedProperty? property) =>
        TryGetProperty(name, flags, null, null, out property);

    /// <summary>Looks up a property with optional exact return and index parameter types. Null leaves a criterion unspecified.</summary>
    public bool TryGetProperty(string name, BindingFlags flags, Type? returnType, Type[]? indexTypes, out GeneratedProperty? property)
    {
        if (name == null)
            throw new ArgumentNullException(nameof(name));
        property = null;
        if (!TryGetProperties(flags, out var properties))
            return false;
        var comparison = (flags & BindingFlags.IgnoreCase) == 0 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        for (int i = 0; i < properties.Count; i++)
        {
            var candidate = properties[i];
            if (!string.Equals(candidate.Name, name, comparison) || returnType != null && returnType != candidate.ValueType ||
                indexTypes != null && !Matches(candidate.ParameterTypes, indexTypes))
                continue;
            if (property is { } nearest)
            {
                if ((returnType != null || indexTypes is { Length: > 0 }) && candidate.Name == nearest.Name &&
                    candidate.ValueType == nearest.ValueType && candidate.DeclaringType != nearest.DeclaringType &&
                    SameIndexParameters(candidate.ParameterTypes, nearest.ParameterTypes))
                    continue;
                throw new AmbiguousMatchException();
            }
            property = candidate;
        }
        return true;
    }

    private static bool SameIndexParameters(IReadOnlyList<Type> first, IReadOnlyList<Type> second)
    {
        if (first.Count != second.Count)
            return false;
        for (int i = 0; i < first.Count; i++)
            if (first[i] != second[i])
                return false;
        return true;
    }

    /// <summary>Returns a precompiled field list for the requested visibility, scope, and inheritance flags.
    /// Returns false and an empty list when the generator cannot supply the complete selection.</summary>
    public virtual bool TryGetFields(BindingFlags flags, out IReadOnlyList<GeneratedDataMember> fields)
    {
        fields = Array.Empty<GeneratedDataMember>();
        return false;
    }

    /// <summary>Finds a field by name using the selected CLR binding flags. A complete search with no match returns true with a null field.</summary>
    public bool TryGetField(string name, BindingFlags flags, out GeneratedDataMember? field)
    {
        if (name == null)
            throw new ArgumentNullException(nameof(name));
        field = null;
        if (!TryGetFields(flags, out var fields))
            return false;
        var comparison = (flags & BindingFlags.IgnoreCase) == 0 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        for (int i = 0; i < fields.Count; i++)
        {
            var candidate = fields[i];
            if (!string.Equals(candidate.Name, name, comparison))
                continue;
            if (field == null)
                field = candidate;
            else if (field.DeclaringType == candidate.DeclaringType)
                throw new AmbiguousMatchException();
        }
        return true;
    }

    public virtual IReadOnlyList<GeneratedCall> Constructors { get; }
    public virtual IReadOnlyList<GeneratedCall> Methods { get; }

    /// <summary>All declared instance fields and properties have usable generated accessors, excluding property backing fields.</summary>
    public bool HasCompleteInstanceAccessors { get; }
    /// <summary>True when this class and each base class up to Object have complete instance accessors.</summary>
    public virtual bool HasCompleteInstanceHierarchy => false;

    /// <summary>All public instance constructors on this source class are represented in the constructor table.</summary>
    public virtual bool HasCompletePublicConstructors => false;

    /// <summary>Initializes the identity of a compiled plan. Derived plans supply their generated metadata tables on demand.</summary>
    protected GeneratedTypePlan(Type type, bool hasCompleteInstanceAccessors)
    {
        Type = type;
        HasCompleteInstanceAccessors = hasCompleteInstanceAccessors;
        Members = Array.Empty<GeneratedDataMember>();
        Constructors = Methods = Array.Empty<GeneratedCall>();
        Events = Array.Empty<GeneratedEvent>();
        Indexers = Array.Empty<GeneratedIndexer>();
        Attributes = Array.Empty<GeneratedAttributeData>();
        NonPublic = GeneratedNonPublicMembers.Empty;
    }
    public GeneratedTypePlan(Type type, GeneratedDataMember[] members, GeneratedCall[] constructors, GeneratedCall[] methods, GeneratedEvent[] events, GeneratedAttributeData[] attributes, bool hasCompleteInstanceAccessors)
        : this(type, members, constructors, methods, events, attributes, hasCompleteInstanceAccessors, Array.Empty<GeneratedIndexer>()) { }

    public GeneratedTypePlan(Type type, GeneratedDataMember[] members, GeneratedCall[] constructors, GeneratedCall[] methods, GeneratedEvent[] events, GeneratedAttributeData[] attributes, bool hasCompleteInstanceAccessors, GeneratedIndexer[] indexers)
        : this(type, members, constructors, methods, events, attributes, hasCompleteInstanceAccessors, indexers, GeneratedNonPublicMembers.Empty) { }

    public GeneratedTypePlan(Type type, GeneratedDataMember[] members, GeneratedCall[] constructors, GeneratedCall[] methods, GeneratedEvent[] events, GeneratedAttributeData[] attributes, bool hasCompleteInstanceAccessors, GeneratedIndexer[] indexers, GeneratedNonPublicMembers nonPublic)
    {
        Type = type;
        NonPublic = nonPublic;
        Indexers = Array.AsReadOnly(indexers);
        Attributes = Array.AsReadOnly(attributes);
        Events = Array.AsReadOnly(events);
        Members = Array.AsReadOnly(members);
        Constructors = Array.AsReadOnly(constructors);
        Methods = Array.AsReadOnly(methods);
        HasCompleteInstanceAccessors = hasCompleteInstanceAccessors;
    }

    public virtual GeneratedDataMember? GetMember(string name, MemberTypes kind) => FindMember(Members, name, kind);

    internal static GeneratedDataMember? FindMember(IReadOnlyList<GeneratedDataMember> members, string name, MemberTypes kind)
    {
        for (int i = 0; i < members.Count; i++)
        {
            var member = members[i];
            if (member.Name == name && member.Kind == kind)
                return member;
        }
        return null;
    }

    /// <summary>Looks up a declared public indexer by metadata name and exact index parameter types.</summary>
    public virtual GeneratedIndexer? GetIndexer(string name, params Type[] indexParameterTypes)
    {
        for (int i = 0; i < Indexers.Count; i++)
        {
            var indexer = Indexers[i];
            if (indexer.Name == name && Matches(indexer.ParameterTypes, indexParameterTypes))
                return indexer;
        }
        return null;
    }
    /// <summary>Looks up a public constructor by its exact parameter types in declaration order.</summary>
    public virtual GeneratedCall? GetConstructor(params Type[] parameterTypes) => Find(Constructors, ".ctor", parameterTypes, Type.EmptyTypes);

    /// <summary>Looks up a declared public method by name and exact parameter types.</summary>
    public virtual GeneratedCall? GetMethod(string name, params Type[] parameterTypes) => Find(Methods, name, parameterTypes, Type.EmptyTypes);

    public virtual GeneratedCall? GetMethod(string name, Type first) =>
        GetMethod(name, new[] { first });
    public virtual GeneratedCall? GetMethod(string name, Type first, Type second) =>
        GetMethod(name, new[] { first, second });
    public virtual GeneratedCall? GetMethod(string name, Type first, Type second, Type third) =>
        GetMethod(name, new[] { first, second, third });
    public virtual GeneratedCall? GetMethod(string name, Type first, Type second, Type third, Type fourth) =>
        GetMethod(name, new[] { first, second, third, fourth });

    public virtual GeneratedCall? GetConstructor(Type first) =>
        GetConstructor(new[] { first });
    public virtual GeneratedCall? GetConstructor(Type first, Type second) =>
        GetConstructor(new[] { first, second });
    public virtual GeneratedCall? GetConstructor(Type first, Type second, Type third) =>
        GetConstructor(new[] { first, second, third });
    public virtual GeneratedCall? GetConstructor(Type first, Type second, Type third, Type fourth) =>
        GetConstructor(new[] { first, second, third, fourth });

    public virtual GeneratedIndexer? GetIndexer(string name, Type first) =>
        GetIndexer(name, new[] { first });
    public virtual GeneratedIndexer? GetIndexer(string name, Type first, Type second) =>
        GetIndexer(name, new[] { first, second });
    public virtual GeneratedIndexer? GetIndexer(string name, Type first, Type second, Type third) =>
        GetIndexer(name, new[] { first, second, third });
    public virtual GeneratedIndexer? GetIndexer(string name, Type first, Type second, Type third, Type fourth) =>
        GetIndexer(name, new[] { first, second, third, fourth });

    /// <summary>Looks up a parameterless method closed over one generic argument.</summary>
    public virtual GeneratedCall? GetGenericMethod(string name, Type genericArgument) =>
        GetGenericMethod(name, new[] { genericArgument }, Type.EmptyTypes);
    /// <summary>Finds a generated closed method by its name, generic arguments and exact parameter types.</summary>
    public virtual GeneratedCall? GetGenericMethod(string name, Type[] genericArguments, params Type[] parameterTypes) =>
        genericArguments.Length == 0 ? null : Find(Methods, name, parameterTypes, genericArguments);

    internal static GeneratedCall? Find(IReadOnlyList<GeneratedCall> calls, string name, Type[] types, Type[] genericArguments)
    {
        for (int i = 0; i < calls.Count; i++)
        {
            var call = calls[i];
            if (call.Name == name && Matches(call.GenericArguments, genericArguments) && Matches(call.ParameterTypes, types))
                return call;
        }
        return null;
    }

    private static bool Matches(IReadOnlyList<Type> parameters, Type[] types)
    {
        if (parameters.Count != types.Length)
            return false;
        for (int i = 0; i < types.Length; i++)
            if (parameters[i] != types[i])
                return false;
        return true;
    }
}
