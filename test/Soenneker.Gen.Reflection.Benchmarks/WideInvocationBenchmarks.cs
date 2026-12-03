using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class WideInvocationBenchmarks
{
    private readonly object[] _args = [1, 2, 3, 4, 5, 6, 7, 8];
    private MethodInfo _method = null!;
    private GeneratedCall _call = null!;

    public static int Sum(int a, int b, int c, int d, int e, int f, int g, int h) => a + b + c + d + e + f + g + h;

    [GlobalSetup]
    public void Setup()
    {
        _method = typeof(WideInvocationBenchmarks).GetMethod(nameof(Sum))!;
        var number = typeof(int);
        _call = GeneratedReflection.GetPlan<WideInvocationBenchmarks>()!.GetMethod(nameof(Sum),
            number, number, number, number, number, number, number, number)!;
        if ((int)GeneratedPositional() != 36) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public object ReflectionReusedArray() => _method.Invoke(null, _args)!;

    [Benchmark]
    public object GeneratedFreshArray() => _call.Invoke(null, new[] { _args[0], _args[1], _args[2], _args[3],
        _args[4], _args[5], _args[6], _args[7] })!;

    [Benchmark]
    public object GeneratedPositional() => _call.Invoke(null, _args[0], _args[1], _args[2], _args[3],
        _args[4], _args[5], _args[6], _args[7])!;
}
