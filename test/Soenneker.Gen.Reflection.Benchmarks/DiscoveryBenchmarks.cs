using System;
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class DiscoveryBenchmarks
{
    [Benchmark(Baseline = true), BenchmarkCategory("EnumValues")]
    public IReadOnlyList<DayOfWeek> ReflectionValues() => Enum.GetValues<DayOfWeek>();
    [Benchmark, BenchmarkCategory("EnumValues")]
    public IReadOnlyList<DayOfWeek> GeneratedValues() =>
        ((GeneratedEnumInfo<DayOfWeek>)GeneratedPlans.GetPlan<DayOfWeek>()!.EnumInfo!).Values;

    [Benchmark(Baseline = true), BenchmarkCategory("Discover")]
    public IReadOnlyList<Type> ReflectionTypes() => typeof(DiscoveryBenchmarks).Assembly.GetTypes()
        .Where(t => !t.IsAbstract && typeof(BenchmarkModel).IsAssignableFrom(t)).ToArray();
    [Benchmark, BenchmarkCategory("Discover")]
    public IReadOnlyList<Type> GeneratedTypes() => GeneratedPlans.GetImplementations<BenchmarkModel>();
}
