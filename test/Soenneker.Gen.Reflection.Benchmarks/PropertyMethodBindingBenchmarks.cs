using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class PropertyMethodBindingBenchmarks
{
    public string Value { get; set; } = "sample";

    private MethodInfo _getter = null!;
    private GeneratedCall _call = null!;
    private Func<PropertyMethodBindingBenchmarks, string> _generated = null!;
    private Func<PropertyMethodBindingBenchmarks, string> _runtime = null!;

    [GlobalSetup]
    public void Setup()
    {
        _ = GeneratedReflection.GetPlan<PropertyMethodBindingBenchmarks>();
        _getter = typeof(PropertyMethodBindingBenchmarks).GetProperty(nameof(Value))!.GetMethod!;
        _call = GeneratedReflection.ResolveCall(_getter)!;
        _generated = _call.GetDelegate<Func<PropertyMethodBindingBenchmarks, string>>()!;
        _runtime = _getter.CreateDelegate<Func<PropertyMethodBindingBenchmarks, string>>();
    }

    [Benchmark(Baseline = true)] public object? ReflectionInvoke() => _getter.Invoke(this, null);
    [Benchmark] public object? GeneratedInvoke() => _call.Invoke(this);
    [Benchmark] public string GeneratedDelegate() => _generated(this);
    [Benchmark] public string ReflectionDelegate() => _runtime(this);
    [Benchmark] public GeneratedCall? Bind() => GeneratedReflection.ResolveCall(_getter);
}
