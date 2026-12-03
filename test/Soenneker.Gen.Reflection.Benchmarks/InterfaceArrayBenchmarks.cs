using System;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class InterfaceArrayBenchmarks
{
    private readonly Type _single = typeof(InterfaceBenchmarkModel);
    private readonly Type _multiple = typeof(InterfaceCountModel);
    private Type RuntimeSingle => _single;
    private Type RuntimeMultiple => _multiple;

    [Benchmark(Baseline = true), BenchmarkCategory("Array")]
    public Type[] RuntimeArray() => RuntimeSingle.GetInterfaces();

    [Benchmark, BenchmarkCategory("Array")]
    public Type[] GeneratedArray() => _single.GetInterfaces();

    [Benchmark(Baseline = true), BenchmarkCategory("Length")]
    public int RuntimeLength() => RuntimeMultiple.GetInterfaces().Length;

    [Benchmark, BenchmarkCategory("Length")]
    public int GeneratedLength() => _multiple.GetInterfaces().Length;

    [Benchmark, BenchmarkCategory("Length")]
    public int LiteralLength() => typeof(InterfaceCountModel).GetInterfaces().Length;
}
