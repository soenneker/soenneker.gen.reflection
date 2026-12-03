using System;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class GenericBaseNameBenchmarks
{
    private readonly Type _type = typeof(BenchmarkTypedTable);
    private GeneratedTypePlan _plan = null!;
    private const string Prefix = "TypedTableBase`1";

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedReflection.GetPlan<BenchmarkTypedTable>()!;
        if (Reflection() is null || Reflection() != WithPlan() || Reflection() != RuntimeType())
            throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public Type? Reflection()
    {
        for (Type? t = _type; t != null && t != typeof(object); t = t.BaseType)
            if (t.IsGenericType && t.Name.StartsWith(Prefix))
                return t;
        return null;
    }

    [Benchmark]
    public Type? WithPlan() =>
        _plan.TryFindGenericBaseByNamePrefix(Prefix, StringComparison.CurrentCulture, out var result) ? result : null;

    [Benchmark]
    public Type? RuntimeType() =>
        GeneratedReflection.GetPlan(_type)?.TryFindGenericBaseByNamePrefix(Prefix, StringComparison.CurrentCulture, out var result) == true ? result : null;
}
