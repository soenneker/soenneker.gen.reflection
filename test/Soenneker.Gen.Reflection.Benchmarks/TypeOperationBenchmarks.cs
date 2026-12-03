using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class TypeOperationBenchmarks
{
    private readonly Type _type = typeof(BenchmarkModel);
    private readonly object _instance = new BenchmarkModel();
    private GeneratedTypePlan _plan = null!;

    private readonly Type _definition = typeof(List<>);
    private readonly Type[] _arguments = { typeof(BenchmarkModel) };

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedPlans.GetPlan<BenchmarkModel>()!;
        _ = GeneratedPlans.GetPlan<List<BenchmarkModel>>();
    }

    [Benchmark(Baseline = true), BenchmarkCategory("GenericType")]
    public Type ReflectionGeneric() => _definition.MakeGenericType(_arguments);

    [Benchmark, BenchmarkCategory("GenericType")]
    public Type? GeneratedGeneric() => GeneratedPlans.GetClosedType(_definition, _arguments);

    [Benchmark(Baseline = true), BenchmarkCategory("Array")]
    public Array ReflectionArray() => Array.CreateInstance(_type, 4);

    [Benchmark, BenchmarkCategory("Array")]
    public Array GeneratedArray() => _plan.CreateArray(4);

    [Benchmark(Baseline = true), BenchmarkCategory("Instance")]
    public bool ReflectionInstance() => _type.IsInstanceOfType(_instance);

    [Benchmark, BenchmarkCategory("Instance")]
    public bool GeneratedInstance() => _plan.IsInstanceOfType(_instance);
}
