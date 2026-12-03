using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class RuntimeInvokeQueryBenchmarks
{
    private readonly RuntimeInvokeTarget _target = new("sample");
    private readonly object?[] _args = ["sample"];

    private readonly object[] _instances = new object[32];

    [GlobalSetup]
    public void Setup()
    {
        if (!Equals(GeneratedMethod(), ReflectionMethod()) || _target.Reads != 64 ||
            ((RuntimeInvokeTarget)GeneratedConstructor()).Read() != ((RuntimeInvokeTarget)ReflectionConstructor()).Read())
            throw new InvalidOperationException();
    }

    [Benchmark(OperationsPerInvoke = 32), BenchmarkCategory("Method")]
    public object? GeneratedMethod()
    {
        var method = _target.GetType().GetMethod(nameof(RuntimeInvokeTarget.Read))!;
        object? result = null;
        for (int i = 0; i < 32; i++) result = method.Invoke(_target, null);
        return result;
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = 32), BenchmarkCategory("Method")]
    public object? ReflectionMethod() => Invoke(_target.GetType().GetMethod(nameof(RuntimeInvokeTarget.Read))!);

    private object? Invoke(MethodInfo method)
    {
        object? result = null;
        for (int i = 0; i < 32; i++) result = method.Invoke(_target, null);
        return result;
    }

    [Benchmark(OperationsPerInvoke = 32), BenchmarkCategory("Constructor")]
    public object GeneratedConstructor()
    {
        var ctor = _target.GetType().GetConstructor([typeof(string)])!;
        for (int i = 0; i < _instances.Length; i++) _instances[i] = ctor.Invoke(_args);
        return _instances[31];
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = 32), BenchmarkCategory("Constructor")]
    public object ReflectionConstructor() => Create(_target.GetType().GetConstructor([typeof(string)])!);

    private object Create(ConstructorInfo ctor)
    {
        for (int i = 0; i < _instances.Length; i++) _instances[i] = ctor.Invoke(_args);
        return _instances[31];
    }
}
