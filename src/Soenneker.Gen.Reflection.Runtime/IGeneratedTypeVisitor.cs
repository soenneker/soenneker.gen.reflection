namespace Soenneker.Gen.Reflection;

/// <summary>Runs a caller-defined operation with the closed type selected by a generated plan.</summary>
public interface IGeneratedTypeVisitor<out TResult>
{
    /// <summary>Receives the selected type as T and returns the operation's result.</summary>
    TResult Visit<T>();
}
