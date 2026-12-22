using System;
using System.Collections.Generic;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Compiled public members and call sites declared on one closed type.</summary>
public class GeneratedTypePlan : IGeneratedInheritedAttributeProvider
{
    /// <summary>Returns the CLR enumeration count for a single member kind and binding flags when the compiler
    /// can determine the complete selection. A false result leaves count at zero.</summary>
    public virtual bool TryGetMemberCount(MemberTypes kind, BindingFlags flags, out int count)
    {
        count = 0;
        return false;
    }

    /// <summary>Public nested type definitions in CLR metadata order, or null when this plan cannot describe the complete selection.</summary>
    public virtual IReadOnlyList<Type>? PublicNestedTypes => null;

    /// <summary>Returns a compiled nested type definition with the exact metadata name, including its generic arity.
    /// Returns null when the plan has no matching accessible definition.</summary>
    public virtual Type? GetDeclaredNestedType(string metadataName, bool includeNonPublic = false) => null;

    public virtual IReadOnlyList<GeneratedAttributeData> InheritedAttributes => Attributes;
    /// <summary>Direct invoker for a closed delegate type whose signature can be represented with boxed arguments.</summary>
    public virtual GeneratedCall? DelegateInvoke => null;
    /// <summary>Invokes a compatible delegate with DynamicInvoke exception semantics. False leaves argument binding to the caller.</summary>
    public virtual bool TryDynamicInvoke(Delegate callback, object?[]? arguments, out object? result)
    {
        result = null;
        return false;
    }

    /// <summary>Calls Visit with the plan's exact type. Returns false when a specialization is unavailable.
    /// Exceptions from the visitor propagate directly.</summary>
    public virtual bool TryVisit<TResult>(IGeneratedTypeVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Visits the exact type with per-call state. False indicates that no generated specialization is available.
    /// Exceptions from the operation propagate directly.</summary>
    public virtual bool TryVisit<TState, TResult>(IGeneratedTypeVisitor<TState, TResult> visitor, TState state, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Returns the first non-array element type and its compiled CLR categories for an array of any rank or nesting depth.</summary>
    public virtual bool TryGetInnermostArrayElement(out Type? element, out GeneratedTypeTraits traits)
    {
        element = null;
        traits = GeneratedTypeTraits.None;
        return false;
    }

    /// <summary>Visits an array's immediate element type. Returns false when no specialization is available.</summary>
    public virtual bool TryVisitElementType<TResult>(IGeneratedTypeVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Passes the compiled open definition and closed generic arguments to the visitor in one dispatch.
    /// Returns false when the plan cannot represent the arguments or their arity.</summary>
    public virtual bool TryVisitGenericArguments<TResult>(IGeneratedGenericTypeVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Visits the immediate generic base class and its one or two closed arguments.
    /// Set inheritedInterfacesOnly to require that the derived class declares no additional interfaces.</summary>
    public virtual bool TryVisitBaseArguments<TResult>(bool inheritedInterfacesOnly, IGeneratedGenericTypeVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Visits the open definition and type arguments of the exact closed interface implemented by this type.
    /// Returns false when the interface has no generated specialization.</summary>
    public virtual bool TryVisitInterfaceArguments<TResult>(Type interfaceType, IGeneratedGenericTypeVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Visits the single CLR generic argument when this type matches the requested open definition.</summary>
    public virtual bool TryVisitGenericArguments<TResult>(Type definition, IGeneratedTypeVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Visits both CLR generic arguments when this type matches the requested open definition.</summary>
    public virtual bool TryVisitGenericArguments<TResult>(Type definition, IGeneratedTypePairVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Visits the closed enum type. Returns false when the plan cannot supply a matching type.</summary>
    public virtual bool TryVisitEnum<TResult>(IGeneratedEnumVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Visits the underlying value type of a nullable type. Returns false when the plan cannot supply a matching type.</summary>
    public virtual bool TryVisitNullableUnderlyingType<TResult>(IGeneratedStructVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = default!;
        return false;
    }

    /// <summary>Tests whether the value can be assigned to this type, including interface variance and nullable boxing.</summary>
    public virtual bool IsInstanceOfType(object? value) => Type.IsInstanceOfType(value);

    /// <summary>Invokes the compiled public parameterless constructor. Nullable value types succeed with a null result.
    /// Constructor exceptions propagate directly. False indicates that no compiled activation is available.</summary>
    public virtual bool TryCreateInstance(out object? instance)
    {
        var constructor = GetConstructor();
        instance = constructor?.Invoke(null);
        return constructor != null;
    }

    /// <summary>Invokes a compiled public constructor for compatible arguments. False leaves overload selection to the caller.
    /// Target exceptions propagate directly.</summary>
    public virtual bool TryCreateInstance(object?[] arguments, out object? instance)
    {
        if (arguments == null) throw new ArgumentNullException(nameof(arguments));
        if (arguments.Length == 0) return TryCreateInstance(out instance);
        instance = null;
        return false;
    }

    /// <summary>Allocates a zero-based, one-dimensional array with this element type.</summary>
    public virtual Array CreateArray(int length) => Array.CreateInstance(Type, length);

    /// <summary>CLR type categories for the selected type. Generated plans embed this mask as a constant.</summary>
    public virtual GeneratedTypeTraits Traits => ReadTraits(Type);

    internal static GeneratedTypeTraits ReadTraits(Type type)
    {
        var flags = GeneratedTypeTraits.None;
        if (type.IsClass) flags |= GeneratedTypeTraits.Class;
        if (type.IsInterface) flags |= GeneratedTypeTraits.Interface;
        if (type.IsValueType) flags |= GeneratedTypeTraits.ValueType;
        if (type.IsEnum) flags |= GeneratedTypeTraits.Enum;
        if (type.IsAbstract) flags |= GeneratedTypeTraits.Abstract;
        if (type.IsSealed) flags |= GeneratedTypeTraits.Sealed;
        if (type.IsPrimitive) flags |= GeneratedTypeTraits.Primitive;
        if (type.IsArray) flags |= GeneratedTypeTraits.Array;
        if (type.IsConstructedGenericType) flags |= GeneratedTypeTraits.ConstructedGenericType;
        if (typeof(Delegate).IsAssignableFrom(type)) flags |= GeneratedTypeTraits.Delegate;
        return flags;
    }

    public virtual TypeCode TypeCode => Type.GetTypeCode(Type);
    /// <summary>The immediate CLR base type. Generated plans return the known type directly when it can be referenced.</summary>
    public virtual Type? BaseType => Type.BaseType;

    public virtual GeneratedTypeShape? Shape => null;

    /// <summary>The number of distinct implemented interfaces, including inherited interfaces.
    /// Returns null when the complete interface hierarchy is unavailable.</summary>
    public virtual int? InterfaceCount => null;

    /// <summary>Tests the implemented interfaces, including inherited ones, for an open generic definition.
    /// Omit the definition to test for any generic interface. Returns null when the plan cannot decide.</summary>
    public virtual bool? ImplementsGenericInterface(Type? genericTypeDefinition = null) => null;

    /// <summary>Tests whether the exact interface type occurs in the implemented interface list.
    /// Returns null if the plan cannot decide. Generic variance conversions are excluded.</summary>
    public virtual bool? ImplementsInterface(Type interfaceType) => null;

    /// <summary>Tests implemented interfaces for an ordinal match on their simple CLR metadata name,
    /// including generic arity. Returns null when the compiler cannot establish presence or absence.</summary>
    public virtual bool? ImplementsInterfaceNamed(string metadataName) => null;

    /// <summary>Searches this type and its base classes for a closed type matching the open generic definition.
    /// A complete search returns true, with null when there is no match. False means runtime discovery is needed.</summary>
    public virtual bool TryFindGenericBase(Type genericTypeDefinition, out Type? closedType)
    {
        closedType = null;
        return false;
    }

    /// <summary>Searches this type and its base classes, nearest first, for a generic type whose CLR name starts with the prefix.
    /// A complete search returns true and a possibly null match. False requests runtime discovery.</summary>
    public virtual bool TryFindGenericBaseByNamePrefix(string prefix, StringComparison comparison, out Type? closedType)
    {
        if (prefix == null) throw new ArgumentNullException(nameof(prefix));
        closedType = null;
        return false;
    }

    /// <summary>Returns a compiled generic argument from this type or a base class matching the open generic definition.
    /// Positions include enclosing type arguments in CLR order. Returns false if the plan cannot supply the requested argument.</summary>
    public virtual bool TryGetGenericBaseArgument(Type genericTypeDefinition, int position, out Type? argument)
    {
        argument = null;
        return false;
    }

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

    /// <summary>Looks up the CLR property type directly. A complete search with no match returns true and a null type.</summary>
    public virtual bool TryGetPropertyType(string name, BindingFlags flags, out Type? valueType)
    {
        bool complete = TryGetProperty(name, flags, out var property);
        valueType = property?.ValueType;
        return complete;
    }

    /// <summary>Looks up the CLR field type directly. A complete search with no match returns true and a null type.</summary>
    public virtual bool TryGetFieldType(string name, BindingFlags flags, out Type? valueType)
    {
        bool complete = TryGetField(name, flags, out var field);
        valueType = field?.ValueType;
        return complete;
    }

    public bool TryGetProperty(string name, BindingFlags flags, out GeneratedProperty? property) =>
        TryGetProperty(name, flags, null, null, out property);

    /// <summary>Looks up a property with optional exact return and index parameter types. Null leaves a criterion unspecified.</summary>
    public virtual bool TryGetProperty(string name, BindingFlags flags, Type? returnType, Type[]? indexTypes, out GeneratedProperty? property)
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
            if (!string.Equals(candidate.Name, name, comparison) || !MatchesProperty(candidate, returnType, indexTypes))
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

    /// <summary>Checks the exact return type and index signature requested for a generated property.</summary>
    protected static bool MatchesProperty(GeneratedProperty property, Type? returnType, Type[]? indexTypes) =>
        (returnType == null || property.ValueType == returnType) && (indexTypes == null || Matches(property.ParameterTypes, indexTypes));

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
    public virtual bool TryGetField(string name, BindingFlags flags, out GeneratedDataMember? field)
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

    /// <summary>Finds a unique compiled public method by metadata name and binding flags without requiring a parameter signature.
    /// Returns false with a null method when the name is missing, ambiguous, or requires runtime binding.</summary>
    public bool TryGetMethod(string name, BindingFlags flags, out GeneratedCall? method) =>
        TryGetMethod(name, flags, null, out method);

    /// <summary>Finds a unique compiled public method, optionally restricting selection to a parameter count.
    /// Returns false with a null method when the selection cannot supply a single compiled signature.</summary>
    public virtual bool TryGetMethod(string name, BindingFlags flags, int? parameterCount, out GeneratedCall? method)
    {
        if (name == null) throw new ArgumentNullException(nameof(name));
        method = null;
        return false;
    }

    public virtual IReadOnlyList<GeneratedCall> Constructors { get; }
    public virtual IReadOnlyList<GeneratedCall> Methods { get; }

    /// <summary>All declared instance fields and properties have usable generated accessors, excluding property backing fields.</summary>
    public bool HasCompleteInstanceAccessors { get; }
    /// <summary>True when this class and each base class up to Object have complete instance accessors.</summary>
    public virtual bool HasCompleteInstanceHierarchy => false;

    /// <summary>All public instance constructors on this source class are represented in the constructor table.</summary>
    public virtual bool HasCompletePublicConstructors => false;

    /// <summary>Finds a compiled specialization when the declaring type has a unique public generic definition
    /// with this metadata name and staticness.</summary>
    protected internal virtual GeneratedCall? BindGenericDefinition(string name, bool isStatic, Type[] arguments) => null;

    /// <summary>Finds an observed specialization using the signature of the supplied generic method definition.</summary>
    protected internal virtual GeneratedCall? BindOverloadedGenericDefinition(MethodInfo definition, Type[] arguments) => null;

    /// <summary>Returns the invoker when exactly one declared public non-generic method has this metadata name.</summary>
    protected virtual GeneratedCall? BindUniquePublicMethod(string name) => null;

    /// <summary>Indicates whether every declared public non-generic method with this metadata name has a compiled invoker.</summary>
    protected virtual bool HasCompletePublicMethodGroup(string name) => false;

    /// <summary>Resolves an observed closed generic method when its CLR return type uniquely identifies its specialization.</summary>
    protected virtual GeneratedCall? BindGenericMethodByReturnType(string name, bool isStatic, Type returnType) => null;

    /// <summary>Resolves an observed specialization whose signature distinguishes it from every other declared overload.</summary>
    protected virtual GeneratedCall? BindDistinctGenericOverload(MethodInfo method, Type[] arguments) => null;

    /// <summary>True when all declared public definitions of this name, staticness and generic arity have a generated specialization for the supplied arguments.</summary>
    protected virtual bool HasCompleteGenericMethodGroup(string name, bool isStatic, Type[] arguments) => false;

    protected virtual bool HasCompleteNonPublicMethodGroup(string name) => false;
    protected virtual bool HasCompleteNonPublicConstructors => false;

    /// <summary>Binds a public constructor or a closed public method declared on this type.
    /// Returns null for unsupported or ambiguous signatures. The returned invoker uses direct-call exception and argument semantics.</summary>
    public GeneratedCall? ResolveCall(MethodBase member) => ResolveCall(member, false);

    /// <summary>Binds a supported descriptor, optionally including non-public declarations with generated accessors.</summary>
    public GeneratedCall? ResolveCall(MethodBase member, bool includeNonPublic)
    {
        if (member == null) throw new ArgumentNullException(nameof(member));
        if (!ReferenceEquals(Type, member.DeclaringType) || member.GetType().Assembly != typeof(object).Assembly ||
            (!member.IsPublic && !includeNonPublic) || Type.ContainsGenericParameters || (member.CallingConvention & CallingConventions.VarArgs) != 0)
            return null;

        IReadOnlyList<GeneratedCall> candidates;
        Type resultType;
        string name;
        Type[]? genericArguments = null;
        if (member is ConstructorInfo && !member.IsStatic && (member.IsPublic ? HasCompletePublicConstructors : HasCompleteNonPublicConstructors))
        {
            candidates = member.IsPublic ? Constructors : NonPublic.Constructors;
            if (candidates.Count == 1) return candidates[0];
            name = ".ctor";
            resultType = Type;
        }
        else if (member is MethodInfo method)
        {
            name = method.Name;
            if (method.IsGenericMethod)
            {
                if (!method.IsPublic || method.IsGenericMethodDefinition) return null;
                var direct = BindGenericMethodByReturnType(name, method.IsStatic, method.ReturnType);
                if (direct != null) return direct;
                genericArguments = method.GetGenericArguments();
                if (!HasCompleteGenericMethodGroup(name, method.IsStatic, genericArguments))
                    return BindDistinctGenericOverload(method, genericArguments);
            }
            else if (method.IsPublic && BindUniquePublicMethod(name) is { } unique) return unique;
            else if (!(member.IsPublic ? HasCompletePublicMethodGroup(name) : HasCompleteNonPublicMethodGroup(name))) return null;
            candidates = member.IsPublic ? Methods : NonPublic.Methods;
            resultType = method.ReturnType;
        }
        else return null;

        bool isStatic = member.IsStatic;
        GeneratedCall? match = null;
        ParameterInfo[]? parameters = null;
        for (int i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            if (candidate.Name != name || candidate.IsStatic != isStatic || !ReferenceEquals(candidate.ReturnType, resultType) ||
                (genericArguments == null ? candidate.GenericArguments.Count != 0 : !Matches(candidate.GenericArguments, genericArguments))) continue;
            if (match != null && parameters == null)
            {
                parameters = member.GetParameters();
                if (!MatchesDescriptor(match, parameters)) match = null;
            }
            if (parameters != null && !MatchesDescriptor(candidate, parameters)) continue;
            if (match != null) return null;
            match = candidate;
        }
        return match;
    }

    protected static bool MatchesDescriptor(GeneratedCall candidate, ParameterInfo[] parameters)
    {
        if (candidate.ParameterCount != parameters.Length) return false;
        for (int i = 0; i < parameters.Length; i++)
            if (!ReferenceEquals(candidate.GetParameterType(i), parameters[i].ParameterType)) return false;
        return true;
    }

    /// <summary>All declared instance constructors, including nonpublic ones, are represented in Constructors.</summary>
    public virtual bool HasCompleteInstanceConstructors => false;

    /// <summary>Returns the first constructor in the compiled table whose sole parameter is a constructed type of the given generic definition.</summary>
    public virtual GeneratedCall? GetConstructorByGenericParameter(Type definition)
    {
        var constructors = Constructors;
        for (int i = 0; i < constructors.Count; i++)
        {
            var call = constructors[i];
            if (call.ParameterCount == 1 && ReferenceEquals(call.GetParameterGenericDefinition(0), definition) && definition != null)
                return call;
        }
        return null;
    }

    /// <summary>Returns the first constructor in the compiled table with no parameter directly constructed from the given generic definition.</summary>
    public virtual GeneratedCall? GetFirstConstructorWithoutGenericParameter(Type definition)
    {
        var constructors = Constructors;
        for (int index = 0; index < constructors.Count; index++)
        {
            var call = constructors[index];
            bool excluded = false;
            for (int i = 0; i < call.ParameterCount && !excluded; i++)
                excluded = definition != null && ReferenceEquals(call.GetParameterGenericDefinition(i), definition);
            if (!excluded) return call;
        }
        return null;
    }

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
    /// <summary>Checks for a public instance constructor by exact CLR parameter type identity and order.
    /// Returns null when the plan lacks enough metadata to decide. This query includes constructors that cannot be invoked by the plan.</summary>
    public virtual bool? HasPublicConstructor(params Type[] parameterTypes)
    {
        if (parameterTypes == null) throw new ArgumentNullException(nameof(parameterTypes));
        if (!HasCompletePublicConstructors) return null;
        var constructors = Constructors;
        for (int i = 0; i < constructors.Count; i++)
            if (constructors[i].HasParameterTypes(parameterTypes)) return true;
        return false;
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

    /// <summary>Invokes an observed parameterless generic method with one runtime type argument.
    /// A successful call can return null. Target exceptions propagate directly.</summary>
    public virtual bool TryInvokeGeneric(string name, Type genericArgument, object? instance, out object? result)
    {
        var method = GetGenericMethod(name, genericArgument);
        result = method?.Invoke(instance);
        return method != null;
    }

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
            if (call.Name == name && Matches(call.GenericArguments, genericArguments) && MatchesParameters(call, types))
                return call;
        }
        return null;
    }

    private static bool MatchesParameters(GeneratedCall call, Type[] types)
    {
        if (call.ParameterCount != types.Length)
            return false;
        for (int i = 0; i < types.Length; i++)
            if (call.GetParameterType(i) != types[i])
                return false;
        return true;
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
