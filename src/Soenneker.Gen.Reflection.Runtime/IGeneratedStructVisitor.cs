namespace Soenneker.Gen.Reflection;

/// <summary>Runs an operation that requires the selected type to satisfy the struct constraint.</summary>
public interface IGeneratedStructVisitor<out TResult>
{
    /// <summary>Receives the compiled type argument and returns the result of the operation.</summary>
    TResult Visit<T>() where T : struct;
}
