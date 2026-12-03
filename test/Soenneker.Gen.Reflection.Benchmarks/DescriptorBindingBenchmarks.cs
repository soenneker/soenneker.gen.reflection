using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class DescriptorBindingBenchmarks
{
    private readonly object?[] _arguments = ["model", 7];
    private ConstructorInfo _descriptor = null!;
    private GeneratedCall _bound = null!;

    [GlobalSetup]
    public void Setup()
    {
        _ = GeneratedReflection.GetPlan<ParameterizedActivationModel>();
        _descriptor = typeof(ParameterizedActivationModel).GetConstructor([typeof(string), typeof(int)])!;
        _bound = GeneratedReflection.ResolveCall(_descriptor)!;
        if (BoundInvoke() is not ParameterizedActivationModel { Name: "model", Count: 7 })
            throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public object ReflectionInvoke() => _descriptor.Invoke(_arguments);

    [Benchmark]
    public object BoundInvoke() => _bound.Invoke(null, _arguments)!;

    [Benchmark]
    public GeneratedCall? Bind() => GeneratedReflection.ResolveCall(_descriptor);
}
