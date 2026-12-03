using System;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class GenericLookupModel
{
    [GenerateGenericDispatch]
    public Type Identify<T>() => typeof(T);

    [GenerateGenericDispatch]
    public Type Identify(Type model) => GeneratedReflection.TryInvokeGeneric(typeof(GenericLookupModel), nameof(Identify), model, this, out var result)
        ? (Type)result! : throw new MissingMethodException();

    public string Pair<T, U>(T value, U second) => $"{value}:{second}";
    public string Pair<T, U>(U second) => second!.ToString()!;
    [GenerateGenericDispatch]
    public Type StructOnly(Type type) => GeneratedReflection.TryInvokeGeneric(typeof(GenericLookupModel), nameof(StructOnly), type, this, out var result)
        ? (Type)result! : throw new MissingMethodException();

    [GenerateGenericDispatch]
    public Type StructOnly<T>() where T : struct => typeof(T);
    public object? Nothing<T>() => null;
    public void Fail<T>() => throw new FormatException();
}
