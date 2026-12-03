using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class MakeGenericTypeBenchmarks
{
    private readonly Type _definition = typeof(List<>);
    private readonly Type[] _hit = { typeof(BenchmarkModel) };
    private readonly Type[] _miss = { Type.GetType("System.DateOnly", true)! };

    [GlobalSetup]
    public void Setup()
    {
        if (RuntimeHit() != typeof(List<BenchmarkModel>))
            throw new InvalidOperationException();
    }

    [Benchmark]
    public Type Literal() => typeof(List<>).MakeGenericType(typeof(BenchmarkModel));

    [Benchmark]
    public Type RuntimeHit() => _definition.MakeGenericType(_hit);

    [Benchmark]
    public Type RuntimeMiss() => _definition.MakeGenericType(_miss);
}
