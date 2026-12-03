using System;
using System.Collections.Generic;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>A generated constructor or ordinary method with an exact signature and a direct invoker.</summary>
public sealed class GeneratedCall : GeneratedDeclaration
{
    private readonly Func<object?, object?[], object?> _invoke;
    private readonly Func<Delegate>? _bind;
    private readonly Type[] _parameterTypes;
    private readonly string[] _parameterNames;

    private readonly bool? _hasByRefParameters;

    /// <summary>True when any parameter is passed by reference, including in and out parameters.</summary>
    public bool HasByRefParameters
    {
        get => _hasByRefParameters ?? Array.Exists(_parameterTypes, static type => type.IsByRef);
        init => _hasByRefParameters = value;
    }

    /// <summary>Number of parameters in the compiled signature.</summary>
    public int ParameterCount => _parameterTypes.Length;

    /// <summary>Tests the entire compiled signature using exact CLR type identity in declaration order.</summary>
    public bool HasParameterTypes(params Type[] types)
    {
        if (types == null) throw new ArgumentNullException(nameof(types));
        if (_parameterTypes.Length != types.Length) return false;
        for (int i = 0; i < types.Length; i++)
            if (!ReferenceEquals(_parameterTypes[i], types[i])) return false;
        return true;
    }

    /// <summary>Reads the name at a zero-based position in the compiled parameter list.</summary>
    public string GetParameterName(int index) => _parameterNames[index];

    /// <summary>Reads the type at a zero-based position in the compiled parameter list.</summary>
    public Type GetParameterType(int index) => _parameterTypes[index];

    public Func<object?, object?, object?, object?, object?, object?>? FixedArityInvoker { private get; init; }
    /// <summary>Compiled positional invoker for signatures with five through eight by-value parameters.</summary>
    public Func<object?, object?, object?, object?, object?, object?, object?, object?, object?, object?>? ExtendedArityInvoker { private get; init; }
    public Func<IReadOnlyList<GeneratedAttributeData>>? ReturnAttributeProvider { private get; init; }
    public IReadOnlyList<GeneratedAttributeData> ReturnAttributes => ReturnAttributeProvider?.Invoke() ?? Array.Empty<GeneratedAttributeData>();
    public Func<int, IReadOnlyList<GeneratedAttributeData>>? ParameterAttributeProvider { private get; init; }

    public Func<int, ParameterAttributes>? ParameterFlagsProvider { private get; init; }
    public Func<int, object?>? ParameterDefaultProvider { private get; init; }
    public Func<int, Type?>? ParameterGenericDefinitionProvider { private get; init; }
    internal Type? GetParameterGenericDefinition(int index)
    {
        if (ParameterGenericDefinitionProvider != null)
            return ParameterGenericDefinitionProvider(index);
        var type = _parameterTypes[index];
        return type.IsGenericType ? type.GetGenericTypeDefinition() : null;
    }
    internal object? ReadParameterDefault(int index) => ParameterDefaultProvider?.Invoke(index);

    /// <summary>Reads one parameter from the compiled signature without allocating a parameter array.</summary>
    public GeneratedParameter GetParameter(int index)
    {
        if ((uint)index >= (uint)ParameterCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        return new GeneratedParameter(this, index, ParameterFlagsProvider?.Invoke(index) ?? ParameterAttributes.None);
    }

    public IReadOnlyList<GeneratedAttributeData> GetParameterAttributes(int index)
    {
        if ((uint)index >= (uint)ParameterCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        return ParameterAttributeProvider?.Invoke(index) ?? Array.Empty<GeneratedAttributeData>();
    }

    public IReadOnlyList<Type> GenericArguments { get; }
    public string Name { get; }
    public Type ReturnType { get; }
    public bool IsStatic { get; }
    public IReadOnlyList<string> ParameterNames { get; }
    public IReadOnlyList<Type> ParameterTypes { get; }

    public GeneratedCall(string name, Type returnType, bool isStatic, string[] parameterNames, Type[] parameterTypes, Func<object?, object?[], object?> invoke, Func<Delegate>? bind = null)
        : this(name, returnType, isStatic, parameterNames, parameterTypes, invoke, bind, Type.EmptyTypes) { }

    public GeneratedCall(string name, Type returnType, bool isStatic, string[] parameterNames, Type[] parameterTypes, Func<object?, object?[], object?> invoke, Func<Delegate>? bind, Type[] genericArguments)
    {
        Name = name;
        GenericArguments = genericArguments.Length == 0 ? Type.EmptyTypes : Array.AsReadOnly(genericArguments);
        ReturnType = returnType;
        IsStatic = isStatic;
        _parameterNames = parameterNames;
        _parameterTypes = parameterTypes;
        ParameterNames = Array.AsReadOnly(parameterNames);
        ParameterTypes = Array.AsReadOnly(parameterTypes);
        _invoke = invoke;
        _bind = bind;
    }

    /// <summary>Returns the compiled open Func or Action when its type is compatible. Instance delegates take the receiver first.</summary>
    public TDelegate? GetDelegate<TDelegate>() where TDelegate : Delegate => _bind?.Invoke() as TDelegate;
    public object? Invoke(object? instance, object? arg0) =>
        FixedArityInvoker != null && ParameterCount == 1 ? FixedArityInvoker(instance, arg0, null, null, null) : Invoke(instance, new[] { arg0 });

    public object? Invoke(object? instance, object? arg0, object? arg1) =>
        FixedArityInvoker != null && ParameterCount == 2 ? FixedArityInvoker(instance, arg0, arg1, null, null) : Invoke(instance, new[] { arg0, arg1 });

    public object? Invoke(object? instance, object? arg0, object? arg1, object? arg2) =>
        FixedArityInvoker != null && ParameterCount == 3 ? FixedArityInvoker(instance, arg0, arg1, arg2, null) : Invoke(instance, new[] { arg0, arg1, arg2 });

    public object? Invoke(object? instance, object? arg0, object? arg1, object? arg2, object? arg3) =>
        FixedArityInvoker != null && ParameterCount == 4 ? FixedArityInvoker(instance, arg0, arg1, arg2, arg3) : Invoke(instance, new[] { arg0, arg1, arg2, arg3 });

    public object? Invoke(object? instance, object? arg0, object? arg1, object? arg2, object? arg3, object? arg4) =>
        ExtendedArityInvoker != null && ParameterCount == 5
            ? ExtendedArityInvoker(instance, arg0, arg1, arg2, arg3, arg4, null, null, null)
            : Invoke(instance, new[] { arg0, arg1, arg2, arg3, arg4 });

    public object? Invoke(object? instance, object? arg0, object? arg1, object? arg2, object? arg3, object? arg4, object? arg5) =>
        ExtendedArityInvoker != null && ParameterCount == 6
            ? ExtendedArityInvoker(instance, arg0, arg1, arg2, arg3, arg4, arg5, null, null)
            : Invoke(instance, new[] { arg0, arg1, arg2, arg3, arg4, arg5 });

    public object? Invoke(object? instance, object? arg0, object? arg1, object? arg2, object? arg3, object? arg4, object? arg5, object? arg6) =>
        ExtendedArityInvoker != null && ParameterCount == 7
            ? ExtendedArityInvoker(instance, arg0, arg1, arg2, arg3, arg4, arg5, arg6, null)
            : Invoke(instance, new[] { arg0, arg1, arg2, arg3, arg4, arg5, arg6 });

    public object? Invoke(object? instance, object? arg0, object? arg1, object? arg2, object? arg3, object? arg4, object? arg5, object? arg6, object? arg7) =>
        ExtendedArityInvoker != null && ParameterCount == 8
            ? ExtendedArityInvoker(instance, arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7)
            : Invoke(instance, new[] { arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7 });

    /// <summary>Invokes using direct C# casts. Static methods and constructors ignore the instance. Target exceptions propagate directly.</summary>
    public object? Invoke(object? instance, params object?[] arguments)
    {
        if (arguments.Length != ParameterCount)
            throw new TargetParameterCountException();
        return _invoke(instance, arguments);
    }
}
