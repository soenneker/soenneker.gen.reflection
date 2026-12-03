using System;

namespace Soenneker.Gen.Reflection;

/// <summary>Requests generated accessors for an assembly model, a concrete generic argument, or model types inferred at calls to an annotated System.Type parameter.</summary>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.GenericParameter | AttributeTargets.Parameter, AllowMultiple = true)]
public sealed class GenerateMemberAccessorsAttribute : Attribute
{
    public GenerateMemberAccessorsAttribute() { }
    public GenerateMemberAccessorsAttribute(Type type) { }
}
