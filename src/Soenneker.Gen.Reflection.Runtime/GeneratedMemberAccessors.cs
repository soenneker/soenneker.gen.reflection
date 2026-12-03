using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Soenneker.Gen.Reflection;

/// <summary>Connects accessors emitted in model-consuming assemblies to libraries binding runtime members.</summary>
public static class GeneratedMemberAccessors
{
    private static readonly ConditionalWeakTable<Type, WeakReference<MemberAccessorResolver>> Resolvers = new();

    /// <summary>Registers a generated resolver. The emitting assembly keeps the resolver alive.</summary>
    public static void Register(Type declaringType, MemberAccessorResolver resolver)
    {
        var entry = Resolvers.GetValue(declaringType, _ => new WeakReference<MemberAccessorResolver>(resolver));
        entry.SetTarget(resolver);
    }

    /// <summary>Returns cached delegates for a runtime member. Either delegate may be null when unavailable.</summary>
    public static (Func<object, object?>? Getter, Action<object, object?>? Setter) Resolve(MemberInfo member)
    {
        if (member.DeclaringType is { } type && Resolvers.TryGetValue(type, out var entry) && entry.TryGetTarget(out var resolve))
            return resolve(member);
        return default;
    }
}
