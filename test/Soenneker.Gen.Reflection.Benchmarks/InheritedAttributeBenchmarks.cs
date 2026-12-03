using System;
using System.ComponentModel;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class InheritedAttributeBenchmarks
{
    private readonly Type _type = typeof(AttributeBenchmarkModel);
    private GeneratedTypePlan _plan = null!;

    [GlobalSetup]
    public void Setup() => _plan = GeneratedPlans.GetPlan<AttributeBenchmarkModel>()!;

    [Benchmark(Baseline = true), BenchmarkCategory("Exists")]
    public bool ReflectionDefined() => _type.IsDefined(typeof(DescriptionAttribute), true);

    [Benchmark, BenchmarkCategory("Exists")]
    public bool GeneratedDefined() => _plan.IsDefined<DescriptionAttribute>(true);

    [Benchmark(Baseline = true), BenchmarkCategory("Construct")]
    public DescriptionAttribute? ReflectionAttribute() => _type.GetCustomAttribute<DescriptionAttribute>(true);

    [Benchmark, BenchmarkCategory("Construct")]
    public DescriptionAttribute? GeneratedAttribute() => _plan.GetCustomAttribute<DescriptionAttribute>(true);
}
