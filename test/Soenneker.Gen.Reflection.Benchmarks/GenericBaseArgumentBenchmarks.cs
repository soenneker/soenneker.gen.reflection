using System;
using System.Data;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class GenericBaseArgumentBenchmarks
{
    private readonly Type _type = typeof(BenchmarkTypedTable);
    private GeneratedTypePlan _plan = null!;

    [GlobalSetup]
    public void Setup() => _plan = GeneratedReflection.GetPlan<BenchmarkTypedTable>()!;

    [Benchmark(Baseline = true)]
    public Type? Reflection()
    {
        for (Type? current = _type; current != null; current = current.BaseType)
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(TypedTableBase<>))
                return current.GetGenericArguments()[0];
        return null;
    }

    [Benchmark]
    public Type? WithPlan() =>
        _plan.TryGetGenericBaseArgument(typeof(TypedTableBase<>), 0, out var row) ? row : null;

    [Benchmark]
    public Type? RuntimeType() =>
        GeneratedReflection.GetPlan(_type)?.TryGetGenericBaseArgument(typeof(TypedTableBase<>), 0, out var row) == true ? row : null;
}
