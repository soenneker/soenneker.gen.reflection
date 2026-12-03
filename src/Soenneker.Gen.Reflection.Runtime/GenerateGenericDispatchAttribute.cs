using System;

namespace Soenneker.Gen.Reflection;

/// <summary>Links a public, parameterless generic method and its same-name Type overload for generated single-type-argument dispatch.
/// Apply to both overloads. The generic method must have one unconstrained type parameter.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class GenerateGenericDispatchAttribute : Attribute { }
