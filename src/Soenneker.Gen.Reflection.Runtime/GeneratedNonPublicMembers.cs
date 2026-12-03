using System;
using System.Collections.Generic;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Compiled non-public declarations. A property with mixed visibility exposes only its non-public accessors here.</summary>
public sealed class GeneratedNonPublicMembers
{
    public static GeneratedNonPublicMembers Empty { get; } = new(Array.Empty<GeneratedDataMember>(), Array.Empty<GeneratedCall>(), Array.Empty<GeneratedCall>());
    public IReadOnlyList<GeneratedDataMember> Members { get; }
    public IReadOnlyList<GeneratedCall> Methods { get; }
    public IReadOnlyList<GeneratedCall> Constructors { get; }

    public GeneratedNonPublicMembers(GeneratedDataMember[] members, GeneratedCall[] constructors, GeneratedCall[] methods)
    {
        Members = Array.AsReadOnly(members);
        Constructors = Array.AsReadOnly(constructors);
        Methods = Array.AsReadOnly(methods);
    }

    public GeneratedDataMember? GetMember(string name, MemberTypes kind) => GeneratedTypePlan.FindMember(Members, name, kind);
    public GeneratedCall? GetMethod(string name, params Type[] parameters) => GeneratedTypePlan.Find(Methods, name, parameters, Type.EmptyTypes);
    public GeneratedCall? GetConstructor(params Type[] parameters) => GeneratedTypePlan.Find(Constructors, ".ctor", parameters, Type.EmptyTypes);

    /// <summary>Finds a non-public constructor with the two specified CLR parameter types without allocating a signature array.</summary>
    public GeneratedCall? GetConstructor(Type first, Type second)
    {
        for (int i = 0; i < Constructors.Count; i++)
        {
            var ctor = Constructors[i];
            if (ctor.ParameterCount == 2 && ctor.GetParameterType(0) == first && ctor.GetParameterType(1) == second)
                return ctor;
        }
        return null;
    }
}
