using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class InferredGenericDispatchBenchmarks
{
    private readonly GenericMethodHost _host = new();
    private readonly MethodInfo _definition = typeof(GenericMethodHost).GetMethod(nameof(GenericMethodHost.Identify), Type.EmptyTypes)!;
    private readonly Type _first = typeof(DateOnly);
    private readonly Type _second = typeof(TimeOnly);
    private MethodInfo _firstMethod = null!;
    private MethodInfo _secondMethod = null!;
    private bool _alternate;

    [GlobalSetup]
    public void Setup()
    {
        _firstMethod = _definition.MakeGenericMethod(_first);
        _secondMethod = _definition.MakeGenericMethod(_second);
        if (Generated() != _first || Generated() != _second) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public object? ConstructAndInvoke()
    {
        var type = (_alternate = !_alternate) ? _first : _second;
        return _definition.MakeGenericMethod(type).Invoke(_host, null);
    }

    [Benchmark]
    public object? PreclosedReflection() => ((_alternate = !_alternate) ? _firstMethod : _secondMethod).Invoke(_host, null);

    [Benchmark]
    public Type Generated()
    {
        var type = (_alternate = !_alternate) ? _first : _second;
        return _host.Identify(type);
    }
}
