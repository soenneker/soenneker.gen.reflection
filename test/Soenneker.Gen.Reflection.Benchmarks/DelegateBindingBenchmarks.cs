using System;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

[MemoryDiagnoser, InProcess, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class DelegateBindingBenchmarks
{
    private readonly BenchmarkModel _model = new();
    private string RuntimeMethod => nameof(BenchmarkModel.ReadValue);
    public static string Absolute(string value) => value;
    public static int Absolute(int value) => Math.Abs(value);

    [Benchmark(Baseline = true), BenchmarkCategory("Instance")]
    public Delegate ReflectionInstance() => Delegate.CreateDelegate(typeof(Func<int>), _model, RuntimeMethod);

    [Benchmark, BenchmarkCategory("Instance")]
    public Delegate GeneratedInstance() => Delegate.CreateDelegate(typeof(Func<int>), _model, nameof(BenchmarkModel.ReadValue));

    private string StaticName => nameof(Absolute);

    [Benchmark(Baseline = true), BenchmarkCategory("Static")]
    public Delegate ReflectionStatic() => Delegate.CreateDelegate(typeof(Func<int, int>), typeof(DelegateBindingBenchmarks), StaticName);

    [Benchmark, BenchmarkCategory("Static")]
    public Delegate GeneratedStatic() => Delegate.CreateDelegate(typeof(Func<int, int>), typeof(DelegateBindingBenchmarks), nameof(Absolute));
}
