using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class ArrayTypeFlowBenchmarks
{
    private readonly Type _element = typeof(Dictionary<string[], int>).GetGenericArguments()[0].GetElementType()!;

    [Benchmark(Baseline = true)]
    public Type Reflection() => Construct(_element);

    private static Type Construct(Type element) => element.MakeArrayType(2);

    [Benchmark]
    public Type Generated() => _element.MakeArrayType(2);
}
