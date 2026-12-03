using System;
using System.Runtime.CompilerServices;

namespace Soenneker.Gen.Reflection;

/// <summary>Finds registered type plans without runtime member discovery.</summary>
public static class GeneratedReflection
{
    private static readonly ConditionalWeakTable<Type, WeakReference<Lazy<GeneratedTypePlan>>> Plans = new();

    /// <summary>Registers a lazily materialized plan owned by the emitting assembly.</summary>
    public static void Register(Type type, Lazy<GeneratedTypePlan> plan) =>
        Plans.GetValue(type, _ => new WeakReference<Lazy<GeneratedTypePlan>>(plan)).SetTarget(plan);

    /// <summary>Requests generation for the concrete type argument and returns its plan when supported.</summary>
    public static GeneratedTypePlan? GetPlan<[GenerateMemberAccessors] T>() => GetPlan(typeof(T));

    /// <summary>Gets the plan for an exact registered runtime type, or null for an unknown type.</summary>
    public static GeneratedTypePlan? GetPlan(Type type) =>
        Plans.TryGetValue(type, out var reference) && reference.TryGetTarget(out var plan) ? plan.Value : null;
}
