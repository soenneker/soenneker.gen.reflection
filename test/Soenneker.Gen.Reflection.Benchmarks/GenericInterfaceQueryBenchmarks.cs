using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class GenericInterfaceQueryBenchmarks
{
    [Params(typeof(Dictionary<int, string>), typeof(BenchmarkModel))]
    public Type Model { get; set; } = null!;

    private GeneratedTypePlan _plan = null!;

    [GlobalSetup]
    public void Setup()
    {
        if (GeneratedReflection.GetPlan<Dictionary<int, string>>() == null || GeneratedReflection.GetPlan<BenchmarkModel>() == null ||
            Reflection() != Generated())
            throw new InvalidOperationException("Expected generated and CLR interface discovery to agree.");
        _plan = GeneratedReflection.GetPlan(Model)!;
    }

    [Benchmark(Baseline = true)]
    public bool Reflection()
    {
        foreach (var candidate in Model.GetInterfaces())
            if (candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                return true;
        return false;
    }

    [Benchmark]
    public bool BoundPlan() => _plan.ImplementsGenericInterface(typeof(IEnumerable<>)) ?? throw new InvalidOperationException();

    [Benchmark]
    public bool Generated() => GeneratedReflection.GetPlan(Model)!.ImplementsGenericInterface(typeof(IEnumerable<>)) ??
                               throw new InvalidOperationException();
}
