using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class PropertySetterBindingBenchmarks
{
    private PropertyInfo _property = null!;
    private Action<object?, object?> _setter = null!;
    private readonly BenchmarkModel _target = new();
    private readonly object _value = 42;

    [GlobalSetup]
    public void Setup()
    {
        _property = typeof(BenchmarkModel).GetProperty(nameof(BenchmarkModel.P31))!;
        _setter = GeneratedReflection.ResolveSetter(_property)!;
        Bound();
        if (_target.P31 != 42) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)] public void Reflection() => _property.SetValue(_target, _value);
    [Benchmark] public void Bound() => _setter(_target, _value);
    [Benchmark] public Action<object?, object?>? Bind() => GeneratedReflection.ResolveSetter(_property);
}
