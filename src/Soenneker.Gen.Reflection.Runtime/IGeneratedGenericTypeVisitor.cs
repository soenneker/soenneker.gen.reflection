using System;

namespace Soenneker.Gen.Reflection;

/// <summary>Receives the open generic definition and its one or two closed arguments in CLR order.</summary>
public interface IGeneratedGenericTypeVisitor<out TResult>
{
    /// <summary>Handles a type with one generic argument.</summary>
    TResult Visit<T>(Type definition);

    /// <summary>Handles a type with two generic arguments, including enclosing type arguments.</summary>
    TResult Visit<TFirst, TSecond>(Type definition);
}
