using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class PropertyValueQueryBenchmarks
{
    public string Name { get; set; } = "sample";
    public string this[int index] { get => Name; set => Name = value; }
    private readonly object?[] _index = [0];
    private readonly object _value = "updated";

    [GlobalSetup]
    public void Setup()
    {
        Write();
        if (!Equals(Read(), _value)) throw new InvalidOperationException();
    }

    [Benchmark]
    public object? IndexRead() => typeof(PropertyValueQueryBenchmarks).GetProperty("Item")!.GetValue(this, _index);

    [Benchmark]
    public void IndexWrite() => typeof(PropertyValueQueryBenchmarks).GetProperty("Item")!.SetValue(this, _value, _index);

    [Benchmark]
    public object? Read() => typeof(PropertyValueQueryBenchmarks).GetProperty(nameof(Name))!.GetValue(this);

    [Benchmark]
    public void Write() => typeof(PropertyValueQueryBenchmarks).GetProperty(nameof(Name))!.SetValue(this, _value);
}
