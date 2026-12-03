using System;
using System.Collections.Generic;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class IndexerBenchmarks
{
    private readonly List<int> _values = new() { 1042 };
    private readonly object?[] _indices = { 0 };
    private readonly object?[] _assignment = { 0, 1042 };
    private GeneratedCall _setter = null!;
    private PropertyInfo _property = null!;
    private GeneratedCall _getter = null!;
    private Func<List<int>, int, int> _generated = null!;
    private Func<List<int>, int, int> _reflection = null!;

    [GlobalSetup]
    public void Setup()
    {
        _property = typeof(List<int>).GetProperty("Item")!;
        _reflection = _property.GetMethod!.CreateDelegate<Func<List<int>, int, int>>();
        var item = GeneratedReflection.GetPlan<List<int>>()!.GetIndexer("Item", typeof(int))!;
        _getter = item.Getter!;
        _setter = item.Setter!;
        _generated = _getter.GetDelegate<Func<List<int>, int, int>>()!;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Read")]
    public int ReflectionRead() => (int)_property.GetValue(_values, _indices)!;
    [Benchmark, BenchmarkCategory("Read")]
    public int GeneratedRead() => (int)_getter.Invoke(_values, _indices)!;
    [Benchmark, BenchmarkCategory("Read")]
    public int GeneratedDelegate() => _generated(_values, 0);
    [Benchmark, BenchmarkCategory("Read")]
    public int ReflectionDelegate() => _reflection(_values, 0);

    [Benchmark(Baseline = true), BenchmarkCategory("Write")]
    public void ReflectionWrite() => _property.SetValue(_values, _assignment[1], _indices);
    [Benchmark, BenchmarkCategory("Write")]
    public void GeneratedWrite() => _setter.Invoke(_values, _assignment);
}
