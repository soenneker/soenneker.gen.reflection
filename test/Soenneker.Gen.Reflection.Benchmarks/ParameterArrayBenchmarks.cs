using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class ParameterArrayBenchmarks
{
    public void Accept(string first, int second, long third, DateTime fourth) { }

    [Benchmark(Baseline = true)]
    public Type[] Reflection()
    {
        var method = typeof(ParameterArrayBenchmarks).GetMethod(nameof(Accept))!;
        return Read(method);
    }

    private static Type[] Read(MethodBase method) => method.GetParameterTypes();

    [Benchmark]
    public Type[] Generated()
    {
        var method = typeof(ParameterArrayBenchmarks).GetMethod(nameof(Accept))!;
        return method.GetParameterTypes();
    }
}
