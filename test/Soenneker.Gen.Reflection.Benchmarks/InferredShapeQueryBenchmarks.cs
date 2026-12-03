using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class InferredShapeQueryBenchmarks
{
    private readonly Type[] _models = [typeof(List<string>), typeof(Dictionary<string, int>)];

    [Params(0, 1)]
    public int Index { get; set; }

    private Type RuntimeType => _models[Index];

    [Benchmark(Baseline = true), BenchmarkCategory("Definition")]
    public Type Reflection() => RuntimeType.GetGenericTypeDefinition();

    [Benchmark, BenchmarkCategory("Definition")]
    public Type Generated() => _models[Index].GetGenericTypeDefinition();

    [Benchmark(Baseline = true), BenchmarkCategory("Arguments")]
    public Type[] ReflectionArguments() => RuntimeType.GetGenericArguments();

    [Benchmark, BenchmarkCategory("Arguments")]
    public Type[] GeneratedArguments() => _models[Index].GetGenericArguments();
}
