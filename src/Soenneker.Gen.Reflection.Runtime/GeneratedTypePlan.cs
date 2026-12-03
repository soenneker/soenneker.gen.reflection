using System;
using System.Collections.Generic;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Compiled public members and call sites declared on one closed type.</summary>
public sealed class GeneratedTypePlan
{
    public IReadOnlyList<GeneratedAttributeData> Attributes { get; }
    public IReadOnlyList<GeneratedEvent> Events { get; }
    public Type Type { get; }
    public IReadOnlyList<GeneratedDataMember> Members { get; }
    public IReadOnlyList<GeneratedCall> Constructors { get; }
    public IReadOnlyList<GeneratedCall> Methods { get; }

    /// <summary>All declared instance fields and properties have usable generated accessors, excluding property backing fields.</summary>
    public bool HasCompleteInstanceAccessors { get; }

    public GeneratedTypePlan(Type type, GeneratedDataMember[] members, GeneratedCall[] constructors, GeneratedCall[] methods, GeneratedEvent[] events, GeneratedAttributeData[] attributes, bool hasCompleteInstanceAccessors)
    {
        Type = type;
        Attributes = Array.AsReadOnly(attributes);
        Events = Array.AsReadOnly(events);
        Members = Array.AsReadOnly(members);
        Constructors = Array.AsReadOnly(constructors);
        Methods = Array.AsReadOnly(methods);
        HasCompleteInstanceAccessors = hasCompleteInstanceAccessors;
    }

    public GeneratedDataMember? GetMember(string name, MemberTypes kind)
    {
        for (int i = 0; i < Members.Count; i++)
        {
            var member = Members[i];
            if (member.Name == name && member.Kind == kind)
                return member;
        }
        return null;
    }

    /// <summary>Looks up a public constructor by its exact parameter types in declaration order.</summary>
    public GeneratedCall? GetConstructor(params Type[] parameterTypes) => Find(Constructors, ".ctor", parameterTypes);

    /// <summary>Looks up a declared public method by name and exact parameter types.</summary>
    public GeneratedCall? GetMethod(string name, params Type[] parameterTypes) => Find(Methods, name, parameterTypes);

    private static GeneratedCall? Find(IReadOnlyList<GeneratedCall> calls, string name, Type[] types)
    {
        for (int i = 0; i < calls.Count; i++)
        {
            var call = calls[i];
            if (call.Name != name || call.ParameterTypes.Count != types.Length)
                continue;
            int j = 0;
            while (j < types.Length && types[j] == call.ParameterTypes[j])
                j++;
            if (j == types.Length)
                return call;
        }
        return null;
    }
}
