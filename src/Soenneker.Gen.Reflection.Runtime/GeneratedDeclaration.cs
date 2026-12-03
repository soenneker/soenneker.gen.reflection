using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection;

public abstract class GeneratedDeclaration : IGeneratedInheritedAttributeProvider
{
    /// <summary>The closed type declaring this member, when supplied by the generated plan.</summary>
    public Type? DeclaringType { get; init; }
    public Func<IReadOnlyList<GeneratedAttributeData>>? InheritedAttributeProvider { private get; init; }
    public IReadOnlyList<GeneratedAttributeData> InheritedAttributes => InheritedAttributeProvider?.Invoke() ?? Attributes;
    public Func<IReadOnlyList<GeneratedAttributeData>>? AttributeProvider { private get; init; }
    public IReadOnlyList<GeneratedAttributeData> Attributes => AttributeProvider?.Invoke() ?? Array.Empty<GeneratedAttributeData>();
}
