using System;
using Soenneker.Gen.Reflection;

public sealed class GenericMethodHost
{
    [GenerateGenericDispatch]
    public Type Identify<T>() => typeof(T);

    [GenerateGenericDispatch]
    public Type Identify(Type type) => GeneratedReflection.TryInvokeGeneric(typeof(GenericMethodHost), nameof(Identify), type, this, out var result)
        ? (Type)result! : throw new MissingMethodException();
}
