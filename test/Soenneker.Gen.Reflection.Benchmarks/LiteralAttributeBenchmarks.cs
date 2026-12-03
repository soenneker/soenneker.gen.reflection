using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class LiteralAttributeBenchmarks
{
    [Benchmark]
    public bool IsDefined() => Attribute.IsDefined(typeof(AttributeBenchmarkModel), typeof(BenchmarkMarkerAttribute));
}
