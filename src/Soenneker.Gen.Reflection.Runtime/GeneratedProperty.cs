using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection;

/// <summary>A property selected by binding flags. Member and Indexer expose the accessors on its declaration.</summary>
public readonly struct GeneratedProperty : IGeneratedInheritedAttributeProvider
{
    public GeneratedDataMember? Member { get; }
    public GeneratedIndexer? Indexer { get; }
    public string Name => Member?.Name ?? Indexer!.Name;
    public Type ValueType => Member?.ValueType ?? Indexer!.ValueType;
    public Type? DeclaringType => Declaration.DeclaringType;
    public IReadOnlyList<Type> ParameterTypes => Indexer?.ParameterTypes ?? Type.EmptyTypes;
    public IReadOnlyList<GeneratedAttributeData> Attributes => Declaration.Attributes;
    public IReadOnlyList<GeneratedAttributeData> InheritedAttributes => Declaration.InheritedAttributes;
    private GeneratedDeclaration Declaration => (GeneratedDeclaration?)Member ?? Indexer!;

    public GeneratedProperty(GeneratedDataMember member)
    {
        Member = member;
        Indexer = null;
    }

    public GeneratedProperty(GeneratedIndexer indexer)
    {
        Member = null;
        Indexer = indexer;
    }
}
