using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class HelperTypeFlowBenchmarks
{
    [Params(false, true)]
    public bool First { get; set; }

    private Type Select<T>(Type alternative) => First ? typeof(Dictionary<string, T>) : alternative;

    private static Type[] Original(Type selected) => selected.GetGenericArguments();

    [Benchmark(Baseline = true)]
    public Type[] Reflection() => Original(Select<Guid>(typeof(List<int>)));

    [Benchmark]
    public Type[] Generated() => Select<Guid>(typeof(List<int>)).GetGenericArguments();
}
