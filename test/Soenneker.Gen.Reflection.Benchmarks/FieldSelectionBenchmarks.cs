using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class FieldSelectionBenchmarks
{
    private readonly Type _type = typeof(BenchmarkModel);
    private GeneratedTypePlan _plan = null!;
    private BindingFlags _flags = BindingFlags.Public | BindingFlags.Instance;

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedPlans.GetPlan<BenchmarkModel>()!;
        if (!_plan.TryGetFields(_flags, out var fields) || fields.Count != _type.GetFields(_flags).Length)
            throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public int ReflectionFields()
    {
        int count = 0;
        foreach (var field in _type.GetFields(_flags))
            count += field.Name.Length;
        return count;
    }

    [Benchmark]
    public int GeneratedFields()
    {
        _plan.TryGetFields(_flags, out var fields);
        int count = 0;
        for (int i = 0; i < fields.Count; i++)
            count += fields[i].Name.Length;
        return count;
    }
}
