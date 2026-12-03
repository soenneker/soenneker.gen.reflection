using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

internal readonly struct GeneratedProviderRegistration
{
    public readonly WeakReference<Assembly>? DeclaringAssembly;
    public readonly WeakReference<Func<Type, bool, GeneratedTypePlan?>> Plans;
    public readonly WeakReference<Func<Type, Type[], Type?>>? ClosedTypes;

    public readonly WeakReference<Func<Type, GeneratedDelegateInvoker?>>? DelegateInvokers;

    public GeneratedProviderRegistration(Func<Type, bool, GeneratedTypePlan?> plans, Func<Type, Type[], Type?>? closedTypes, Func<Type, GeneratedDelegateInvoker?>? invokers, Assembly? declaringAssembly)
    {
        DeclaringAssembly = declaringAssembly == null ? null : new WeakReference<Assembly>(declaringAssembly);
        DelegateInvokers = invokers == null ? null : new WeakReference<Func<Type, GeneratedDelegateInvoker?>>(invokers);
        Plans = new WeakReference<Func<Type, bool, GeneratedTypePlan?>>(plans);
        ClosedTypes = closedTypes == null ? null : new WeakReference<Func<Type, Type[], Type?>>(closedTypes);
    }
}
