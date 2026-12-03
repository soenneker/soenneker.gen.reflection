using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class InferredArrayCreationBenchmarks
{
    private readonly Type _element = typeof(int);
    private readonly int[] _lengths = [2, 3];
    private readonly int[] _zeroBounds = [0, 0];

    [Benchmark]
    public Array Vector() => Array.CreateInstance(_element, 6);

    [Benchmark]
    public Array Matrix() => Array.CreateInstance(_element, _lengths);

    [Benchmark]
    public Array MatrixWithBounds() => Array.CreateInstance(_element, _lengths, _zeroBounds);
}
