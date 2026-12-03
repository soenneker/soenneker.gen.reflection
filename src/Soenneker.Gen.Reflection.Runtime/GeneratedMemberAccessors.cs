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

    /// <summary>Returns generated delegates for a runtime member. Either delegate may be null when unavailable.</summary>
    public static (Func<object, object?>? Getter, Action<object, object?>? Setter) Resolve(MemberInfo member) =>
        Resolve(member, includeNonPublic: false);

    /// <summary>Resolves the available public and, when requested, non-public accessors independently.</summary>
    public static (Func<object, object?>? Getter, Action<object, object?>? Setter) Resolve(MemberInfo member, bool includeNonPublic)
    {
        var access = ResolveWithCheckedSetter(member, includeNonPublic);
        return (access.Getter, access.Setter);
    }

    /// <summary>Resolves the member's generated accessors in one lookup. The checked setter assigns compatible values
    /// and returns false for incompatible values. It is null for read-only members and legacy resolvers.</summary>
    public static (Func<object, object?>? Getter, Action<object, object?>? Setter, Func<object?, object?, bool>? CheckedSetter)
        ResolveWithCheckedSetter(MemberInfo member, bool includeNonPublic = false)
    {
        if (member.DeclaringType is not { } type) return default;
        var resolvers = Volatile.Read(ref _legacyResolvers);
        if (resolvers != null && resolvers.TryGetValue(type, out var entry) && entry.TryGetTarget(out var resolve))
        {
            var legacy = resolve(member);
            return (legacy.Getter, legacy.Setter, null);
        }
        var plan = GeneratedReflection.GetPlan(type);
        if (plan == null) return default;
        Type valueType;
        bool isStatic;
        switch (member)
        {
            case FieldInfo field:
                valueType = field.FieldType;
                isStatic = field.IsStatic;
                break;
            case PropertyInfo property when property.GetIndexParameters().Length == 0 && (property.GetMethod ?? property.SetMethod) is { } accessor:
                valueType = property.PropertyType;
                isStatic = accessor.IsStatic;
                break;
            default:
                return default;
        }
        var data = plan.GetMember(member.Name, member.MemberType);
        if (data?.ValueType != valueType || data.IsStatic != isStatic) data = null;
        var writable = data;
        var getter = data?.Getter;
        if (includeNonPublic && (getter == null || data?.Setter == null))
        {
            var hidden = plan.NonPublic.GetMember(member.Name, member.MemberType);
            if (hidden?.ValueType == valueType && hidden.IsStatic == isStatic)
            {
                getter ??= hidden.Getter;
                if (data?.Setter == null) writable = hidden;
            }
        }
        return (getter, writable?.Setter, writable?.CheckedSetter);
    }
}
