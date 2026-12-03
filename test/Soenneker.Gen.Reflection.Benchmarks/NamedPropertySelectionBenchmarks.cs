using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[MemoryDiagnoser, InProcess]
public class NamedPropertySelectionBenchmarks
{
    private readonly Type _type = typeof(BenchmarkModel);
    private GeneratedTypePlan _plan = null!;
    private string _name = null!;
    private BindingFlags _flags = BindingFlags.Public | BindingFlags.Instance;

    [Params("P31", "Missing")]
    public string Name { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        _name = new string(Name.ToCharArray());
        _plan = GeneratedPlans.GetPlan<BenchmarkModel>()!;
        if (Generated() != Reflection() || GeneratedType() != Reflection()) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public Type? Reflection() => _type.GetProperty(_name, _flags)?.PropertyType;

    [Benchmark]
    public Type? Generated() => _plan.TryGetProperty(_name, _flags, out var property) ? property?.ValueType : null;

    [Benchmark]
    public Type? GeneratedType() => _plan.TryGetPropertyType(_name, _flags, out var type) ? type : null;
}
