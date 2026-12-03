using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Reads individual signature values from CLR member descriptors. Known call sites use compiled signatures.</summary>
public static class GeneratedParameterExtensions
{
    /// <summary>Returns the number of parameters on a method or constructor.</summary>
    public static int GetParameterCount(this MethodBase member) => member.GetParameters().Length;

    /// <summary>Returns the name of a method or constructor parameter at its zero-based position.</summary>
    public static string? GetParameterName(this MethodBase member, int position) => member.GetParameters()[position].Name;

    /// <summary>Returns the CLR type of a method or constructor parameter at its zero-based position.</summary>
    public static Type GetParameterType(this MethodBase member, int position) => member.GetParameters()[position].ParameterType;

    /// <summary>Returns the number of index parameters on a property.</summary>
    public static int GetParameterCount(this PropertyInfo member) => member.GetIndexParameters().Length;

    /// <summary>Returns the name of a property index parameter at its zero-based position.</summary>
    public static string? GetParameterName(this PropertyInfo member, int position) => member.GetIndexParameters()[position].Name;

    /// <summary>Returns the CLR type of a property index parameter at its zero-based position.</summary>
    public static Type GetParameterType(this PropertyInfo member, int position) => member.GetIndexParameters()[position].ParameterType;

    /// <summary>Returns the method or constructor parameter types in declaration order. Each nonempty result is independently writable.</summary>
    public static Type[] GetParameterTypes(this MethodBase member) => ReadTypes(member.GetParameters());

    /// <summary>Returns the property index parameter types in declaration order. Each nonempty result is independently writable.</summary>
    public static Type[] GetParameterTypes(this PropertyInfo member) => ReadTypes(member.GetIndexParameters());

    private static Type[] ReadTypes(ParameterInfo[] parameters)
    {
        if (parameters.Length == 0) return Type.EmptyTypes;
        var types = new Type[parameters.Length];
        for (int i = 0; i < types.Length; i++)
            types[i] = parameters[i].ParameterType;
        return types;
    }

    /// <summary>Tests the entire method or constructor signature using exact CLR type identity in declaration order.</summary>
    public static bool HasParameterTypes(this MethodBase member, params Type[] types) => Matches(member.GetParameters(), types);

    /// <summary>Tests the entire property index signature using exact CLR type identity in declaration order.</summary>
    public static bool HasParameterTypes(this PropertyInfo member, params Type[] types) => Matches(member.GetIndexParameters(), types);

    private static bool Matches(ParameterInfo[] parameters, Type[] types)
    {
        if (types == null) throw new ArgumentNullException(nameof(types));
        if (parameters.Length != types.Length) return false;
        for (int i = 0; i < types.Length; i++)
            if (!ReferenceEquals(parameters[i].ParameterType, types[i])) return false;
        return true;
    }
}
