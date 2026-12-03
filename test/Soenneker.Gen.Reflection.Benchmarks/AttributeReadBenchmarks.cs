using System.Reflection;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class AttributeReadBenchmarks
{
    [Benchmark]
    public object? Inherited() => typeof(AttributeBenchmarkModel).GetCustomAttribute<BenchmarkMarkerAttribute>();

    [Benchmark]
    public object InheritedArray() => typeof(AttributeBenchmarkModel).GetCustomAttributes<BenchmarkMarkerAttribute>();

    [Benchmark]
    public object? PropertyAttribute() => typeof(AttributeBenchmarkModel).GetProperty(nameof(AttributeBenchmarkBase.Count))!
        .GetCustomAttribute<BenchmarkMarkerAttribute>();

    [Benchmark]
    public object? ConstructorAttribute() => typeof(AttributeBenchmarkBase).GetConstructor(System.Type.EmptyTypes)!
        .GetCustomAttribute<BenchmarkMarkerAttribute>();

    [Benchmark]
    public object? OverloadedReturnAttribute() => typeof(AttributeBenchmarkBase).GetMethod(nameof(AttributeBenchmarkBase.Read), [typeof(int)])!
        .ReturnParameter.GetCustomAttribute<BenchmarkMarkerAttribute>();

    [Benchmark]
    public object? DirectMiss() => typeof(AttributeBenchmarkModel).GetCustomAttribute<BenchmarkMarkerAttribute>(false);
}
