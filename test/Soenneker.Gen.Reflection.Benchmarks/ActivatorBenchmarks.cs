using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class ActivatorBenchmarks
{
    private readonly Type _type = typeof(BenchmarkModel);

    [Benchmark]
    public Array ArrayFromLiteral() => Array.CreateInstance(typeof(BenchmarkModel), 4);

    [Benchmark]
    public object? FromLiteral() => Activator.CreateInstance(typeof(BenchmarkModel));

    [Benchmark]
    public object? FromRuntimeType() => Activator.CreateInstance(_type);

    [Benchmark]
    public BenchmarkModel FromGeneric() => Activator.CreateInstance<BenchmarkModel>();
}
