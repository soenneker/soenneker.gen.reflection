using System;

namespace Soenneker.Gen.Reflection;

/// <summary>Generates an assembly-local catalog of accessible concrete source types assignable to a contract.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class GenerateTypeCatalogAttribute : Attribute
{
    public GenerateTypeCatalogAttribute(Type contract) { }
}
