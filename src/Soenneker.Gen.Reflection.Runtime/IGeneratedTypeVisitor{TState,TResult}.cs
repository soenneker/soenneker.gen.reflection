namespace Soenneker.Gen.Reflection;

/// <summary>Runs a caller-defined operation on a generated type with state supplied for this invocation.</summary>
public interface IGeneratedTypeVisitor<in TState, out TResult>
{
    /// <summary>Invokes the operation with the exact closed type and the caller's state.</summary>
    TResult Visit<T>(TState state);
}
