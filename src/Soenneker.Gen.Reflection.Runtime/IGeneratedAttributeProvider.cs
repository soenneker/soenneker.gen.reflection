using System.Collections.Generic;

namespace Soenneker.Gen.Reflection;

public interface IGeneratedAttributeProvider
{
    /// <summary>Representable attributes declared directly on this declaration, in metadata order.</summary>
    IReadOnlyList<GeneratedAttributeData> Attributes { get; }
}
