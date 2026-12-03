using System;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class TypeIdentityVisitor : IGeneratedTypeVisitor<Type>, IGeneratedTypeVisitor<int, (Type, int)>
{
    public (Type, int) Visit<T>(int state) => (typeof(T), state);

    public Type Visit<T>() => typeof(T);
}
