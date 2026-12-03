using System;
using System.Collections.Generic;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>A parameter in a compiled constructor or method signature.</summary>
public readonly struct GeneratedParameter : IGeneratedAttributeProvider
{
    private readonly GeneratedCall _call;
    private readonly ParameterAttributes _flags;
    public int Position { get; }
    public string Name => _call.GetParameterName(Position);
    public Type ParameterType => _call.GetParameterType(Position);
    public Type? GenericTypeDefinition => _call.GetParameterGenericDefinition(Position);
    public bool IsOptional => (_flags & ParameterAttributes.Optional) != 0;
    public bool IsIn => (_flags & ParameterAttributes.In) != 0;
    public bool IsOut => (_flags & ParameterAttributes.Out) != 0;
    public bool HasDefaultValue => (_flags & ParameterAttributes.HasDefault) != 0;
    public object? DefaultValue => HasDefaultValue ? _call.ReadParameterDefault(Position) : IsOptional ? Missing.Value : DBNull.Value;
    public IReadOnlyList<GeneratedAttributeData> Attributes => _call.GetParameterAttributes(Position);

    internal GeneratedParameter(GeneratedCall call, int position, ParameterAttributes flags)
    {
        _call = call;
        Position = position;
        _flags = flags;
    }
}
