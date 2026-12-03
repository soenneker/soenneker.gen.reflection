using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class InferredAttributePresenceBenchmarks
{
    private readonly Type[] _types = [typeof(AttributeBenchmarkModel), typeof(ParameterizedActivationModel), typeof(BenchmarkMarkerAttribute)];

    [Params(0, 1, 2)]
    public int Index { get; set; }

    private Type RuntimeType => _types[Index];

    [Benchmark(Baseline = true)]
    public bool Reflection() => Attribute.IsDefined(RuntimeType, typeof(BenchmarkMarkerAttribute));

    [Benchmark]
    public bool Generated() => Attribute.IsDefined(_types[Index], typeof(BenchmarkMarkerAttribute));
}
