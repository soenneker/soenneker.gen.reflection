using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class OverloadedIndexerBenchmarks
{
    private readonly object?[] _indices = [7];
    public int this[int index] => index + 1;
    public int this[string index] => index.Length;

    [Benchmark(Baseline = true, OperationsPerInvoke = 64)]
    public int Reflection()
    {
        var property = typeof(OverloadedIndexerBenchmarks).GetProperty("Item", [typeof(int)])!;
        return ReadProperty(property);
    }

    private int ReadProperty(PropertyInfo property)
    {
        int total = 0;
        for (int i = 0; i < 64; i++)
            total += (int)property.GetValue(this, _indices)!;
        return total;
    }

    [Benchmark(OperationsPerInvoke = 64)]
    public int Generated()
    {
        var property = typeof(OverloadedIndexerBenchmarks).GetProperty("Item", [typeof(int)])!;
        int total = 0;
        for (int i = 0; i < 64; i++)
            total += (int)property.GetValue(this, _indices)!;
        return total;
    }
}
