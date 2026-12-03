using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class MethodSignatureDiscoveryBenchmarks
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance;
    private Type _type = typeof(MethodSignatureDiscoveryBenchmarks);
    private string _name = nameof(Project);
    private MethodInfo _method = null!;
    private GeneratedTypePlan _plan = null!;

    public int Project(string text, int index) => text[index];

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedReflection.GetPlan<MethodSignatureDiscoveryBenchmarks>()!;
        _method = _type.GetMethod(_name, Flags)!;
        if (Reflection() != typeof(int) || RuntimeType() != typeof(int) || HeldPlan() != typeof(int))
            throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public Type Reflection() => _type.GetMethod(_name, Flags)!.GetParameters()[1].ParameterType;

    [Benchmark]
    public Type HeldMethod() => _method.GetParameters()[1].ParameterType;

    [Benchmark]
    public Type? RuntimeType() => GeneratedReflection.GetPlan(_type)!.TryGetMethod(_name, Flags, out var method) ? method!.GetParameterType(1) : null;

    [Benchmark]
    public Type? HeldPlan() => _plan.TryGetMethod(_name, Flags, out var method) ? method!.GetParameterType(1) : null;
}
