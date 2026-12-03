using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class MethodInvokeQueryBenchmarks
{
    private readonly object?[] _arguments = ["abc"];
    private int _total;

    public void Append(string value) => _total += value.Length;

    [GlobalSetup]
    public void Setup()
    {
        ReusedMethod();
        if (_total != 96) throw new InvalidOperationException();
    }

    [Benchmark]
    public void LookupAndInvoke() => typeof(MethodInvokeQueryBenchmarks).GetMethod(nameof(Append))!.Invoke(this, _arguments);

    [Benchmark(OperationsPerInvoke = 32)]
    public void ReusedMethod()
    {
        var method = typeof(MethodInvokeQueryBenchmarks).GetMethod(nameof(Append))!;
        for (int i = 0; i < 32; i++)
            method.Invoke(this, _arguments);
    }
}
