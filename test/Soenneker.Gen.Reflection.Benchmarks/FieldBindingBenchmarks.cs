using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class FieldBindingBenchmarks
{
    public string Text = "initial";
    private FieldInfo _descriptor = null!;
    private Func<object?, object?> _read = null!;
    private Action<object?, object?> _write = null!;

    [GlobalSetup]
    public void Setup()
    {
        _descriptor = typeof(FieldBindingBenchmarks).GetField(nameof(Text))!;
        _read = GeneratedReflection.ResolveFieldGetter(_descriptor)!;
        _write = GeneratedReflection.ResolveFieldSetter(_descriptor)!;
        _write(this, "updated");
        if (!Equals(_read(this), "updated")) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Read")] public object? ReflectionRead() => _descriptor.GetValue(this);
    [Benchmark, BenchmarkCategory("Read")] public object? BoundRead() => _read(this);
    [Benchmark(Baseline = true), BenchmarkCategory("Write")] public void ReflectionWrite() => _descriptor.SetValue(this, "value");
    [Benchmark, BenchmarkCategory("Write")] public void BoundWrite() => _write(this, "value");
}
