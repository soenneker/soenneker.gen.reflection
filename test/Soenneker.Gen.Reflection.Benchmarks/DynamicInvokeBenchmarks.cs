using System;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class DynamicInvokeBenchmarks
{
    private readonly Func<int, int> _typed = value => value + 1;
    private readonly Delegate _registered = Reader<string>(value => value.Length);
    private readonly Delegate _unknown = Identity<long>();
    private readonly Delegate _observed = (Func<double, double>)(value => value + 1);
    private readonly object?[] _doubles = [4.0];
    private static Delegate Identity<T>() => (Func<T, T>)(value => value);
    private static Delegate Reader<T>(Func<T, int> reader) => reader;
    private readonly object?[] _ints = [4];
    private readonly object?[] _strings = ["four"];
    private readonly object?[] _longs = [4L];
    private readonly object?[] _shorts = [(short)4];

    [GlobalSetup]
    public void Setup()
    {
        if (GeneratedPlans.GetPlan<Func<string, int>>() == null || !Equals(Registered(), 4))
            throw new InvalidOperationException();
    }

    [Benchmark] public object? Typed() => _typed.DynamicInvoke(_ints);
    [Benchmark] public object? Registered() => _registered.DynamicInvoke(_strings);
    [Benchmark] public object? Observed() => _observed.DynamicInvoke(_doubles);
    [Benchmark] public object? Unknown() => _unknown.DynamicInvoke(_longs);
    [Benchmark] public object? Conversion() => _typed.DynamicInvoke(_shorts);
}
