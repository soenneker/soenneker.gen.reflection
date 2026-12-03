using System;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class ParameterTypeBenchmarks
{
    public int this[int key, string name] => key + name.Length;

    [Benchmark(Baseline = true)]
    public Type Reflection() => typeof(ParameterTypeBenchmarks).GetProperty("Item")!.GetIndexParameters()[1].ParameterType;

    [Benchmark]
    public Type Generated() => typeof(ParameterTypeBenchmarks).GetProperty("Item")!.GetParameterType(1);
}
