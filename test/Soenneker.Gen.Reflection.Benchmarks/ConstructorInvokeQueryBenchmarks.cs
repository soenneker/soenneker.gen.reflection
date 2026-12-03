using System;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class ConstructorInvokeQueryBenchmarks
{
    private readonly object?[] _arguments = ["sample", 7];
    private readonly object?[] _results = new object?[32];

    private readonly Type _type = typeof(ParameterizedActivationModel);
    private GeneratedTypePlan _plan = null!;

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedReflection.GetPlan<ParameterizedActivationModel>()!;
        if (RuntimeType() is not ParameterizedActivationModel { Count: 7 } || HeldPlan() is not ParameterizedActivationModel { Name: "sample" })
            throw new InvalidOperationException();
        ReusedConstructor();
        if (_results[31] is not ParameterizedActivationModel) throw new InvalidOperationException();
    }

    [Benchmark]
    public object LookupAndInvoke() =>
        typeof(ParameterizedActivationModel).GetConstructor([typeof(string), typeof(int)])!.Invoke(_arguments);

    [Benchmark]
    public object? RuntimeType() => GeneratedReflection.TryActivate(_type, _arguments, out var result) ? result : null;

    [Benchmark]
    public object? HeldPlan() => _plan.TryCreateInstance(_arguments, out var result) ? result : null;

    [Benchmark(OperationsPerInvoke = 32)]
    public void ReusedConstructor()
    {
        var ctor = typeof(ParameterizedActivationModel).GetConstructor([typeof(string), typeof(int)])!;
        for (int i = 0; i < _results.Length; i++)
            _results[i] = ctor.Invoke(_arguments);
    }
}
