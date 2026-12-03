using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>A compiled field or property with typed dispatch for its declared generic arguments.</summary>
public sealed class GeneratedDataMember<TFirst, TSecond>(string name, Type valueType, MemberTypes kind, bool isStatic,
    Func<object?, object?>? getter, Action<object?, object?>? setter)
    : GeneratedDataMember(name, valueType, kind, isStatic, getter, setter)
{
    public override bool TryVisitGenericArguments<TResult>(IGeneratedTypePairVisitor<TResult> visitor, out TResult result)
    {
        if (visitor == null) throw new ArgumentNullException(nameof(visitor));
        result = visitor.Visit<TFirst, TSecond>();
        return true;
    }
}
