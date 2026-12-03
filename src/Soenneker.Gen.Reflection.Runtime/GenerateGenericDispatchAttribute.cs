using System;

namespace Soenneker.Gen.Reflection;

/// <summary>Links a public, parameterless generic method and its same-name Type overload for generated single-type-argument dispatch.
/// Apply to both overloads. The generic method must have one type parameter. Only specializations satisfying its constraints are emitted.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class GenerateGenericDispatchAttribute : Attribute
{
    /// <summary>Allows the generator to replace a call to this Type overload with the matching generic overload
    /// for a known type argument. Set this only when both overloads have equivalent behavior for that argument.</summary>
    public bool AllowDirectCall { get; set; }
}
