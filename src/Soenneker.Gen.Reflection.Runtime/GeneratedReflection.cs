using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Finds registered type plans without runtime member discovery.</summary>
public static class GeneratedReflection
{
    private static readonly object Gate = new();
    private static GeneratedProviderRegistration[] _providers = Array.Empty<GeneratedProviderRegistration>();

    /// <summary>Registers one resolver per emitting assembly. A true second argument restricts the resolver to types declared in that assembly. The assembly keeps its resolver alive.</summary>
    public static void RegisterProvider(Func<Type, bool, GeneratedTypePlan?> provider) => RegisterProvider(provider, null);

    /// <summary>Registers plan and closed generic type resolvers owned by one emitting assembly.</summary>
    public static void RegisterProvider(Func<Type, bool, GeneratedTypePlan?> provider, Func<Type, Type[], Type?>? closedTypes) =>
        RegisterProvider(provider, closedTypes, null);

    /// <summary>Registers the compiled type, generic type and delegate resolvers owned by an emitting assembly.</summary>
    public static void RegisterProvider(Func<Type, bool, GeneratedTypePlan?> provider, Func<Type, Type[], Type?>? closedTypes, Func<Type, GeneratedDelegateInvoker?>? invokers) =>
        RegisterProvider(provider, closedTypes, invokers, null);

    /// <summary>Registers an assembly's compiled resolvers. Only plans for types defined by declaringAssembly
    /// can win the declared-only lookup. A null assembly leaves ownership selection to the resolver.</summary>
    public static void RegisterProvider(Func<Type, bool, GeneratedTypePlan?> provider, Func<Type, Type[], Type?>? closedTypes,
        Func<Type, GeneratedDelegateInvoker?>? invokers, Assembly? declaringAssembly)
    {
        if (provider == null)
            throw new ArgumentNullException(nameof(provider));
        lock (Gate)
        {
            var providers = new GeneratedProviderRegistration[_providers.Length + 1];
            providers[0] = new GeneratedProviderRegistration(provider, closedTypes, invokers, declaringAssembly);
            int count = 1;
            foreach (var weak in _providers)
                if (weak.Plans.TryGetTarget(out var existing) && existing != provider)
                    providers[count++] = weak;
            if (count != providers.Length)
                Array.Resize(ref providers, count);
            Volatile.Write(ref _providers, providers);
        }
    }

    /// <summary>Finds a compiled closed generic type across participating assemblies. An unobserved combination returns null.</summary>
    public static Type? GetClosedType(Type definition, params Type[] arguments) =>
        GetClosedTypeFromOtherProviders(definition, arguments, null);

    /// <summary>Searches other assemblies after a generated caller has checked its own closed types.</summary>
    public static Type? GetClosedTypeFromOtherProviders(Type definition, Type[] arguments, Func<Type, Type[], Type?>? localResolver)
    {
        if (definition == null || arguments == null)
            return null;
        foreach (var registration in Volatile.Read(ref _providers))
            if (registration.ClosedTypes is { } weak && weak.TryGetTarget(out var resolve) && !ReferenceEquals(resolve, localResolver) &&
                resolve(definition, arguments) is { } type)
                return type;
        return null;
    }

    private static ConditionalWeakTable<Type, WeakReference<Lazy<GeneratedTypePlan>>>? _legacyPlans;

    /// <summary>Registers a lazily materialized plan owned by the emitting assembly.</summary>
    public static void Register(Type type, Lazy<GeneratedTypePlan> plan)
    {
        var plans = LazyInitializer.EnsureInitialized(ref _legacyPlans)!;
        plans.GetValue(type, _ => new WeakReference<Lazy<GeneratedTypePlan>>(plan)).SetTarget(plan);
    }

    /// <summary>Requests generation for the concrete type argument and returns its plan when supported.</summary>
    public static GeneratedTypePlan? GetPlan<[GenerateMemberAccessors] T>() => GetPlan(typeof(T));

    /// <summary>Resolves a runtime descriptor to its declaring type's generated invoker.
    /// Keep the result for repeated direct invocation. Returns null when a binding cannot be established.</summary>
    public static GeneratedCall? ResolveCall(MethodBase member) => ResolveCall(member, false);

    /// <summary>Resolves a descriptor to a generated invoker, optionally including non-public methods and constructors.</summary>
    public static GeneratedCall? ResolveCall(MethodBase member, bool includeNonPublic)
    {
        if (member == null) throw new ArgumentNullException(nameof(member));
        return member.DeclaringType is { } owner && GetPlan(owner) is GeneratedCompiledTypePlan plan ? plan.ResolveCall(member, includeNonPublic) : null;
    }

    /// <summary>Resolves a public generic method definition and observed type arguments to a compiled invoker.
    /// Returns null for unsupported definitions or unobserved specializations.</summary>
    public static GeneratedCall? ResolveGenericCall(MethodInfo definition, params Type[] arguments)
    {
        if (definition == null) throw new ArgumentNullException(nameof(definition));
        if (arguments == null) throw new ArgumentNullException(nameof(arguments));
        if (definition.GetType().Assembly != typeof(object).Assembly || !definition.IsGenericMethodDefinition ||
            !definition.IsPublic || definition.DeclaringType is not { ContainsGenericParameters: false } owner)
            return null;
        var plan = GetPlan(owner);
        if (plan == null || !ReferenceEquals(plan.Type, owner)) return null;
        return plan.BindGenericDefinition(definition.Name, definition.IsStatic, arguments)
            ?? plan.BindOverloadedGenericDefinition(definition, arguments);
    }

    /// <summary>Binds a selected CLR property to its generated public, parameterless static getter.
    /// Each invocation reads the current value and wraps getter exceptions as PropertyInfo.GetValue does.</summary>
    public static Func<object?>? ResolveStaticGetter(PropertyInfo property) =>
        ResolveProperty(property, false, true, out _)?.StaticPropertyGetter;

    /// <summary>Binds a public instance getter without index parameters. Returns null for unsupported descriptors.
    /// The delegate validates the target and wraps getter exceptions as PropertyInfo.GetValue does.</summary>
    public static Func<object?, object?>? ResolveInstanceGetter(PropertyInfo property) =>
        ResolveProperty(property, false, false, out _)?.InstancePropertyGetter;

    /// <summary>Binds a public, non-indexed property setter with PropertyInfo.SetValue semantics.
    /// Compatible values use the compiled setter. Values requiring CLR binder conversions use the supplied descriptor.
    /// Returns null for unsupported descriptors.</summary>
    public static Action<object?, object?>? ResolveSetter(PropertyInfo property)
    {
        if (ResolveProperty(property, true, null, out var plan) is not { CheckedSetter: { } assign } member)
            return null;
        bool isStatic = member.IsStatic;
        return (target, value) =>
        {
            if ((isStatic || plan!.IsInstanceOfType(target)) && !ReferenceEquals(value, Missing.Value))
            {
                try
                {
                    if (assign(target, value)) return;
                }
                catch (Exception error) { throw new TargetInvocationException(error); }
            }
            property.SetValue(target, value);
        };
    }

    /// <summary>Binds a public field to a generated reader with FieldInfo.GetValue target and exception semantics.
    /// Returns null when no compatible generated field is available.</summary>
    public static Func<object?, object?>? ResolveFieldGetter(FieldInfo field)
    {
        if (ResolveField(field, out var plan) is not { Getter: { } read } member) return null;
        if (!member.IsStatic)
            return target => plan!.IsInstanceOfType(target) ? read(target) : field.GetValue(target);
        if (field.IsLiteral) return read;
        return target =>
        {
            try { return read(target); }
            catch (TypeInitializationException error) { throw new TargetInvocationException(error); }
        };
    }

    /// <summary>Binds a writable public field to a generated writer. Values requiring CLR conversions
    /// and incompatible instance targets use FieldInfo.SetValue. Returns null for unsupported fields.</summary>
    public static Action<object?, object?>? ResolveFieldSetter(FieldInfo field)
    {
        if (ResolveField(field, out var plan) is not { CheckedSetter: { } assign } member || field.IsLiteral || field.IsInitOnly)
            return null;
        bool isStatic = member.IsStatic;
        return (target, value) =>
        {
            if (isStatic || plan!.IsInstanceOfType(target))
            {
                try { if (assign(target, value)) return; }
                catch (TypeInitializationException error) when (isStatic) { throw new TargetInvocationException(error); }
            }
            field.SetValue(target, value);
        };
    }

    private static GeneratedDataMember? ResolveField(FieldInfo field, out GeneratedTypePlan? plan)
    {
        if (field == null) throw new ArgumentNullException(nameof(field));
        plan = null;
        if (field.GetType().Assembly != typeof(object).Assembly || !field.IsPublic ||
            field.DeclaringType is not { ContainsGenericParameters: false } owner) return null;
        // Decimal constants are emitted as static readonly storage. An inlined decimal would bypass type initialization.
        if (field.IsStatic && field.IsInitOnly && field.FieldType == typeof(decimal)) return null;
        plan = GetPlan(owner);
        var member = plan?.GetMember(field.Name, MemberTypes.Field);
        return member?.ValueType == field.FieldType && member.IsStatic == field.IsStatic ? member : null;
    }

    private static GeneratedDataMember? ResolveProperty(PropertyInfo property, bool write, bool? isStatic, out GeneratedTypePlan? plan)
    {
        if (property == null) throw new ArgumentNullException(nameof(property));
        plan = null;
        if (property.GetType().Assembly != typeof(object).Assembly || property.DeclaringType is not { ContainsGenericParameters: false } owner)
            return null;
        var accessor = write ? property.SetMethod : property.GetMethod;
        if (accessor is not { IsPublic: true } || (isStatic.HasValue && accessor.IsStatic != isStatic.Value) || property.GetIndexParameters().Length != 0)
            return null;
        plan = GetPlan(owner);
        var member = plan?.GetMember(property.Name, MemberTypes.Property);
        return member?.ValueType == property.PropertyType && member.IsStatic == accessor.IsStatic ? member : null;
    }

    /// <summary>Creates an instance for a registered runtime type with a compiled public parameterless constructor.</summary>
    public static bool TryCreateInstance([GenerateMemberAccessors] Type type, out object? instance)
    {
        var plan = GetPlan(type);
        if (plan != null)
            return plan.TryCreateInstance(out instance);
        instance = null;
        return false;
    }

    /// <summary>Tries a compiled constructor with Activator exception semantics. A false result calls for CLR overload selection.</summary>
    public static bool TryActivate([GenerateMemberAccessors] Type type, object?[]? arguments, out object? instance)
    {
        if (type?.GetType() == typeof(object).GetType() && GetPlan(type) is GeneratedCompiledTypePlan plan && ReferenceEquals(plan.Type, type))
        {
            try
            {
                return arguments == null || arguments.Length == 0
                    ? plan.TryCreateInstance(out instance)
                    : plan.TryCreateInstance(arguments, out instance);
            }
            catch (Exception error) { throw new System.Reflection.TargetInvocationException(error); }
        }
        instance = null;
        return false;
    }

    /// <summary>Invokes a runtime delegate using its registered compiled signature. Returns false when CLR binding is needed.</summary>
    public static bool TryDynamicInvoke(Delegate callback, object?[]? arguments, out object? result) =>
        TryDynamicInvokeFromOtherProviders(callback, arguments, null, out result);

    /// <summary>Searches after a generated caller has checked its local delegate signatures.</summary>
    public static bool TryDynamicInvokeFromOtherProviders(Delegate callback, object?[]? arguments, Func<Type, GeneratedDelegateInvoker?>? localResolver, out object? result)
    {
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        var type = callback.GetType();
        foreach (var registration in Volatile.Read(ref _providers))
            if (registration.DelegateInvokers is { } weak && weak.TryGetTarget(out var resolve) && !ReferenceEquals(resolve, localResolver) && resolve(type) is { } invoke)
                return invoke(callback, arguments, out result);
        var plan = GetPlan(type);
        if (plan != null) return plan.TryDynamicInvoke(callback, arguments, out result);
        result = null;
        return false;
    }

    /// <summary>Gets the generated constant values, names and lookup functions for a concrete enum.</summary>
    public static GeneratedEnumInfo<T>? GetEnum<[GenerateMemberAccessors] T>() where T : struct, Enum =>
        GetPlan(typeof(T))?.EnumInfo as GeneratedEnumInfo<T>;

    /// <summary>Finds an observed single-argument generic specialization across emitting assemblies, including call sites outside the model assembly.</summary>
    public static GeneratedCall? GetGenericMethod(Type declaringType, string name, Type genericArgument)
    {
        foreach (var weak in Volatile.Read(ref _providers))
            if (weak.Plans.TryGetTarget(out var provider) && provider(declaringType, false)?.GetGenericMethod(name, genericArgument) is { } method)
                return method;
        return null;
    }

    /// <summary>Looks up a closed generic method across providers by its generic arguments and exact parameter types.</summary>
    public static GeneratedCall? GetGenericMethod(Type declaringType, string name, Type[] genericArguments, Type[] parameterTypes)
    {
        foreach (var weak in Volatile.Read(ref _providers))
            if (weak.Plans.TryGetTarget(out var provider) &&
                provider(declaringType, false)?.GetGenericMethod(name, genericArguments, parameterTypes) is { } method)
                return method;
        return null;
    }

    /// <summary>Invokes a parameterless generic specialization observed in a participating assembly.</summary>
    public static bool TryInvokeGeneric(Type declaringType, string name, Type genericArgument, object? instance, out object? result)
    {
        foreach (var registration in Volatile.Read(ref _providers))
            if (registration.Plans.TryGetTarget(out var provider) && provider(declaringType, false) is { } plan &&
                plan.TryInvokeGeneric(name, genericArgument, instance, out result))
                return true;
        result = null;
        return false;
    }

    /// <summary>Runs a visitor with the exact generic definition and arguments supplied by the first capable provider.
    /// The CLR generic arguments are identical across emitting assemblies. False indicates no available specialization.</summary>
    public static bool TryVisitGenericArguments<TResult>(Type type, IGeneratedGenericTypeVisitor<TResult> visitor, out TResult result)
    {
        if (type == null) throw new ArgumentNullException(nameof(type));
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        foreach (var registration in Volatile.Read(ref _providers))
            if (registration.Plans.TryGetTarget(out var resolve) && resolve(type, false) is { } plan &&
                plan.TryVisitGenericArguments(visitor, out result))
                return true;

        var plans = Volatile.Read(ref _legacyPlans);
        if (plans != null && plans.TryGetValue(type, out var reference) && reference.TryGetTarget(out var legacy))
            return legacy.Value.TryVisitGenericArguments(visitor, out result);
        result = default!;
        return false;
    }

    /// <summary>Reads a generated member count for an exact registered runtime type without enumerating descriptors.
    /// Returns false when the type, member kind, or binding flags require CLR lookup.</summary>
    public static bool TryGetMemberCount([GenerateMemberAccessors] Type type, MemberTypes kind, BindingFlags flags, out int count)
    {
        if (GetPlan(type) is { } plan) return plan.TryGetMemberCount(kind, flags, out count);
        count = 0;
        return false;
    }

    /// <summary>Gets the plan for an exact registered runtime type, or null for an unknown type.</summary>
    public static GeneratedTypePlan? GetPlan([GenerateMemberAccessors] Type type)
    {
        if (type == null)
            throw new ArgumentNullException(nameof(type));
        var providers = Volatile.Read(ref _providers);
        // Prefer the model assembly: imported symbols can omit private declarations.
        if (providers.Length > 1)
        {
            // Custom Type implementations can override equality and Assembly. Let providers decide for those.
            var assembly = type.GetType() == typeof(object).GetType() ? type.Assembly : null;
            foreach (var registration in providers)
            {
                if (assembly != null && registration.DeclaringAssembly is { } owner &&
                    owner.TryGetTarget(out var candidate) && !ReferenceEquals(candidate, assembly))
                    continue;
                if (registration.Plans.TryGetTarget(out var provider) && provider(type, true) is { } owned)
                    return owned;
            }
        }
        foreach (var weak in providers)
            if (weak.Plans.TryGetTarget(out var provider) && provider(type, false) is { } found)
                return found;
        var plans = Volatile.Read(ref _legacyPlans);
        return plans != null && plans.TryGetValue(type, out var reference) && reference.TryGetTarget(out var plan) ? plan.Value : null;
    }
}