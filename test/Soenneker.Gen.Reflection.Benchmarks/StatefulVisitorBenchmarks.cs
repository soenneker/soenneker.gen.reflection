using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class StatefulVisitorBenchmarks : IGeneratedTypeVisitor<Array, object?>
{
    private readonly Type _element = typeof(string);
    private readonly Array _values = new[] { "first" };
    private object?[] _arguments = null!;
    private MethodInfo _definition = null!;
    private Func<Array, object?> _bound = null!;
    private GeneratedTypePlan _plan = null!;

    public static object? First<T>(Array values) => ((T[])values)[0];

    object? IGeneratedTypeVisitor<Array, object?>.Visit<T>(Array state) => First<T>(state);

    [GlobalSetup]
    public void Setup()
    {
        _arguments = [_values];
        _definition = typeof(StatefulVisitorBenchmarks).GetMethod(nameof(First))!;
        _bound = _definition.MakeGenericMethod(_element).CreateDelegate<Func<Array, object?>>();
        _plan = GeneratedReflection.GetPlan<string>()!;
        if (!Equals(Reflection(), Generated()) || !Equals(BoundPlan(), BoundDelegate()))
            throw new InvalidOperationException("Dispatch strategies returned different values.");
    }

    [Benchmark(Baseline = true)]
    public object? Reflection() => _definition.MakeGenericMethod(_element).Invoke(null, _arguments);

    [Benchmark]
    public object? BoundDelegate() => _bound(_values);

    [Benchmark]
    public object? Generated() => GeneratedReflection.GetPlan(_element)!.TryVisit(this, _values, out var result) ? result : throw new InvalidOperationException();

    [Benchmark]
    public object? BoundPlan() => _plan.TryVisit(this, _values, out var result) ? result : throw new InvalidOperationException();
}
