namespace Soenneker.Gen.Reflection;

/// <summary>Runs an operation with both generic arguments of a closed type in CLR order.</summary>
public interface IGeneratedTypePairVisitor<out TResult>
{
    /// <summary>Receives the first and second type arguments and returns the operation's result.</summary>
    TResult Visit<TFirst, TSecond>();
}
