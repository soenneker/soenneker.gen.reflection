using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class NestedTypeBenchmarks
{
    public sealed class First;
    public sealed class Second;
    public sealed class Third<T>;

    private readonly Type _owner = typeof(NestedTypeBenchmarks);
    private readonly string _name = "Third`1";
    private GeneratedTypePlan _plan = null!;

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedReflection.GetPlan<NestedTypeBenchmarks>()!;
        if (_plan.GetDeclaredNestedType(_name) != Lookup() || _plan.PublicNestedTypes!.Count != Enumerate().Length)
            throw new InvalidOperationException();
    }

    [Benchmark]
    public Type? Lookup() => _owner.GetNestedType(_name);

    [Benchmark]
    public Type[] Enumerate() => _owner.GetNestedTypes();

    [Benchmark]
    public Type? PlanLookup() => _plan.GetDeclaredNestedType(_name);

    [Benchmark]
    public IReadOnlyList<Type> PlanEnumeration() => _plan.PublicNestedTypes!;
}
