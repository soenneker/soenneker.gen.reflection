using System;

namespace Soenneker.Gen.Reflection;

/// <summary>Requests accessors for a model type, or for concrete arguments supplied to an annotated generic parameter.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.GenericParameter, AllowMultiple = true)]
public sealed class GenerateMemberAccessorsAttribute : Attribute
{
    public GenerateMemberAccessorsAttribute() { }
    public GenerateMemberAccessorsAttribute(Type type) { }
}
