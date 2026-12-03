using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class TypeVisitorBenchmarks : IGeneratedTypeVisitor<object>
{
    private readonly Type _element = typeof(BenchmarkModel);
    private Type _list = null!;
    private GeneratedTypePlan _plan = null!;

    object IGeneratedTypeVisitor<object>.Visit<T>() => new List<T>();

    [GlobalSetup]
    public void Setup()
    {
        _list = typeof(List<>).MakeGenericType(_element);
        _plan = GeneratedReflection.GetPlan<BenchmarkModel>()!;
        if (RuntimePlan().GetType() != _list || BoundPlan().GetType() != _list) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public object ConstructAndActivate() => Activator.CreateInstance(typeof(List<>).MakeGenericType(_element))!;

    [Benchmark]
    public object PreclosedActivator() => Activator.CreateInstance(_list)!;

    [Benchmark]
    public object RuntimePlan() => GeneratedReflection.GetPlan(_element)!.TryVisit(this, out var result) ? result : throw new InvalidOperationException();

    [Benchmark]
    public object BoundPlan() => _plan.TryVisit(this, out var result) ? result : throw new InvalidOperationException();
}
