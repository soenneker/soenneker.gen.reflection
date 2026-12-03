using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class PropertySelectionBenchmarks
{
    private readonly Type _type = typeof(BenchmarkModel);
    private BindingFlags _flags = BindingFlags.Instance | BindingFlags.Public;
    private GeneratedTypePlan _plan = null!;

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedPlans.GetPlan<BenchmarkModel>()!;
        if (!_plan.TryGetProperties(_flags, out var selected) || selected.Count != _type.GetProperties(_flags).Length)
            throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public int ReflectionProperties()
    {
        int total = 0;
        foreach (var property in _type.GetProperties(_flags))
            total += property.Name.Length;
        return total;
    }

    [Benchmark]
    public int GeneratedProperties()
    {
        _plan.TryGetProperties(_flags, out var properties);
        int total = 0;
        for (int i = 0; i < properties.Count; i++)
            total += properties[i].Name.Length;
        return total;
    }
}
