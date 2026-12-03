using System;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class DelegateInvokeBenchmarks
{
    private readonly Func<int, int> _increment = static value => value + 1;
    private readonly object?[] _arguments = { 41 };
    private int _value = 41;
    private GeneratedCall _call = null!;
    private Func<Func<int, int>, int, int> _typed = null!;

    [GlobalSetup]
    public void Setup()
    {
        _call = GeneratedPlans.GetPlan<Func<int, int>>()!.DelegateInvoke!;
        _typed = _call.GetDelegate<Func<Func<int, int>, int, int>>()!;
    }

    [Benchmark(Baseline = true)]
    public object? DynamicInvoke() => _increment.DynamicInvoke(_arguments);

    [Benchmark]
    public object? GeneratedInvoke() => _call.Invoke(_increment, _arguments);

    [Benchmark]
    public int TypedInvoke() => _typed(_increment, _value);
}
