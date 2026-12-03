using System;
using System.Collections.Generic;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>A generated constructor or ordinary method with an exact signature and a direct invoker.</summary>
public sealed class GeneratedCall
{
    private readonly Func<object?, object?[], object?> _invoke;
    private readonly Func<Delegate>? _bind;
    public string Name { get; }
    public Type ReturnType { get; }
    public bool IsStatic { get; }
    public IReadOnlyList<string> ParameterNames { get; }
    public IReadOnlyList<Type> ParameterTypes { get; }

    public GeneratedCall(string name, Type returnType, bool isStatic, string[] parameterNames, Type[] parameterTypes, Func<object?, object?[], object?> invoke, Func<Delegate>? bind = null)
    {
        Name = name;
        ReturnType = returnType;
        IsStatic = isStatic;
        ParameterNames = Array.AsReadOnly(parameterNames);
        ParameterTypes = Array.AsReadOnly(parameterTypes);
        _invoke = invoke;
        _bind = bind;
    }

    /// <summary>Returns the compiled open Func or Action when its type is compatible. Instance delegates take the receiver first.</summary>
    public TDelegate? GetDelegate<TDelegate>() where TDelegate : Delegate => _bind?.Invoke() as TDelegate;
    /// <summary>Invokes using direct C# casts. Static methods and constructors ignore the instance. Target exceptions propagate directly.</summary>
    public object? Invoke(object? instance, params object?[] arguments)
    {
        if (arguments.Length != ParameterTypes.Count)
            throw new TargetParameterCountException();
        return _invoke(instance, arguments);
    }
}
