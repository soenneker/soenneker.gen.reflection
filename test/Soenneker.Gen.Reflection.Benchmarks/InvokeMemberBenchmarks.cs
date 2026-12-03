using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class InvokeMemberBenchmarks
{
    private readonly BenchmarkModel _model = new() { P31 = 42 };
    private readonly Type _type = typeof(BenchmarkModel);
    private Type RuntimeType => _type;

    [Benchmark(Baseline = true), BenchmarkCategory("Property")]
    public object? ReflectionRead() => RuntimeType.InvokeMember("P31", BindingFlags.GetProperty, null, _model, null);

    [Benchmark, BenchmarkCategory("Property")]
    public object? GeneratedRead() => _type.InvokeMember("P31", BindingFlags.GetProperty, null, _model, null);

    [Benchmark(Baseline = true), BenchmarkCategory("Method")]
    public object? ReflectionMethod() => RuntimeType.InvokeMember("ReadValue", BindingFlags.InvokeMethod, null, _model, null);

    [Benchmark, BenchmarkCategory("Method")]
    public object? GeneratedMethod() => _type.InvokeMember("ReadValue", BindingFlags.InvokeMethod, null, _model, null);

    private readonly object?[] _arguments = [3];

    [Benchmark(Baseline = true), BenchmarkCategory("Overload")]
    public object? ReflectionOverload() => RuntimeType.InvokeMember("AddValue", BindingFlags.InvokeMethod, null, _model, _arguments);

    [Benchmark, BenchmarkCategory("Overload")]
    public object? GeneratedOverload() => _type.InvokeMember("AddValue", BindingFlags.InvokeMethod, null, _model, _arguments);
}
