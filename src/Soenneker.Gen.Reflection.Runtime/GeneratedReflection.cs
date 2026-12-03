using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Threading;

namespace Soenneker.Gen.Reflection;

/// <summary>Finds registered type plans without runtime member discovery.</summary>
public static class GeneratedReflection
{
    private static readonly object Gate = new();
    private static WeakReference<Func<Type, bool, GeneratedTypePlan?>>[] _providers = Array.Empty<WeakReference<Func<Type, bool, GeneratedTypePlan?>>>();

    /// <summary>Registers one resolver per emitting assembly. A true second argument restricts the resolver to types declared in that assembly. The assembly keeps its resolver alive.</summary>
    public static void RegisterProvider(Func<Type, bool, GeneratedTypePlan?> provider)
    {
        if (provider == null)
            throw new ArgumentNullException(nameof(provider));
        lock (Gate)
        {
            var providers = new List<WeakReference<Func<Type, bool, GeneratedTypePlan?>>>(_providers.Length + 1);
            providers.Add(new WeakReference<Func<Type, bool, GeneratedTypePlan?>>(provider));
            foreach (var weak in _providers)
                if (weak.TryGetTarget(out var existing) && existing != provider)
                    providers.Add(weak);
            Volatile.Write(ref _providers, providers.ToArray());
        }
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

    /// <summary>Gets the generated constant values, names and lookup functions for a concrete enum.</summary>
    public static GeneratedEnumInfo<T>? GetEnum<[GenerateMemberAccessors] T>() where T : struct, Enum =>
        GetPlan(typeof(T))?.EnumInfo as GeneratedEnumInfo<T>;

    /// <summary>Finds an observed single-argument generic specialization across emitting assemblies, including call sites outside the model assembly.</summary>
    public static GeneratedCall? GetGenericMethod(Type declaringType, string name, Type genericArgument)
    {
        foreach (var weak in Volatile.Read(ref _providers))
            if (weak.TryGetTarget(out var provider) && provider(declaringType, false)?.GetGenericMethod(name, genericArgument) is { } method)
                return method;
        return null;
    }
    /// <summary>Gets the plan for an exact registered runtime type, or null for an unknown type.</summary>
    public static GeneratedTypePlan? GetPlan(Type type)
    {
        if (type == null)
            throw new ArgumentNullException(nameof(type));
        var providers = Volatile.Read(ref _providers);
        // Prefer the model assembly: imported symbols can omit private declarations.
        if (providers.Length > 1)
            foreach (var weak in providers)
                if (weak.TryGetTarget(out var provider) && provider(type, true) is { } owned)
                    return owned;
        foreach (var weak in providers)
            if (weak.TryGetTarget(out var provider) && provider(type, false) is { } found)
                return found;
        var plans = Volatile.Read(ref _legacyPlans);
        return plans != null && plans.TryGetValue(type, out var reference) && reference.TryGetTarget(out var plan) ? plan.Value : null;
    }
}