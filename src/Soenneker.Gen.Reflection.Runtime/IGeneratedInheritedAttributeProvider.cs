using System.Collections.Generic;

namespace Soenneker.Gen.Reflection;

public interface IGeneratedInheritedAttributeProvider : IGeneratedAttributeProvider
{
    /// <summary>Representable attributes on this declaration and its base declarations, following AttributeUsage inheritance and multiplicity.</summary>
    IReadOnlyList<GeneratedAttributeData> InheritedAttributes { get; }
}
