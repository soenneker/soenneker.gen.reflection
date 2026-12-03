using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class InstancePropertyGetterBenchmarks
{
    private PropertyInfo _property = null!;
    private Func<object?, object?> _getter = null!;
    private readonly object _target = new PropertyMethodBindingBenchmarks();

    [GlobalSetup]
    public void Setup()
    {
        _property = typeof(PropertyMethodBindingBenchmarks).GetProperty(nameof(PropertyMethodBindingBenchmarks.Value))!;
        _getter = GeneratedReflection.ResolveInstanceGetter(_property)!;
        if (!Equals(Bound(), Reflection())) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)] public object? Reflection() => _property.GetValue(_target);
    [Benchmark] public object? Bound() => _getter(_target);
    [Benchmark] public Func<object?, object?>? Bind() => GeneratedReflection.ResolveInstanceGetter(_property);
}
