using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Soenneker.Gen.Reflection;

/// <summary>Connects accessors emitted in model-consuming assemblies to libraries binding runtime members.</summary>
public static class GeneratedMemberAccessors
{
    private static ConditionalWeakTable<Type, WeakReference<MemberAccessorResolver>>? _legacyResolvers;

    /// <summary>Registers a generated resolver. The emitting assembly keeps the resolver alive.</summary>
    public static void Register(Type declaringType, MemberAccessorResolver resolver)
    {
        var resolvers = LazyInitializer.EnsureInitialized(ref _legacyResolvers)!;
        var entry = resolvers.GetValue(declaringType, _ => new WeakReference<MemberAccessorResolver>(resolver));
        entry.SetTarget(resolver);
    }

    /// <summary>Returns cached delegates for a runtime member. Either delegate may be null when unavailable.</summary>
    public static (Func<object, object?>? Getter, Action<object, object?>? Setter) Resolve(MemberInfo member) =>
        Resolve(member, includeNonPublic: false);

    /// <summary>Resolves the available public and, when requested, non-public accessors independently.</summary>
    public static (Func<object, object?>? Getter, Action<object, object?>? Setter) Resolve(MemberInfo member, bool includeNonPublic)
    {
        if (member.DeclaringType is not { } type) return default;
        var resolvers = Volatile.Read(ref _legacyResolvers);
        if (resolvers != null && resolvers.TryGetValue(type, out var entry) && entry.TryGetTarget(out var resolve))
            return resolve(member);
        var plan = GeneratedReflection.GetPlan(type);
        var data = plan?.GetMember(member.Name, member.MemberType);
        if (includeNonPublic && (data?.Getter == null || data.Setter == null))
        {
            var hidden = plan?.NonPublic.GetMember(member.Name, member.MemberType);
            return (data?.Getter ?? hidden?.Getter, data?.Setter ?? hidden?.Setter);
        }
        return (data?.Getter, data?.Setter);
    }
}
