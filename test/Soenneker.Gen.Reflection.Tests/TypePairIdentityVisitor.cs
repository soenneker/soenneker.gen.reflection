using System;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class TypePairIdentityVisitor : IGeneratedTypePairVisitor<(Type, Type)>
{
    public (Type, Type) Visit<TFirst, TSecond>() => (typeof(TFirst), typeof(TSecond));
}
