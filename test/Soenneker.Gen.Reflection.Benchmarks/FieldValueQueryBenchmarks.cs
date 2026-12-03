using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class FieldValueQueryBenchmarks
{
    public string Text = "sample";
    private readonly object _value = "updated";

    private FieldValueQueryBenchmarks[] _targets = null!;

    [GlobalSetup]
    public void Setup()
    {
        _targets = new FieldValueQueryBenchmarks[32];
        for (int i = 0; i < _targets.Length; i++)
            _targets[i] = new FieldValueQueryBenchmarks();
        Write();
        if (!ReferenceEquals(Read(), _value)) throw new InvalidOperationException();
    }

    [Benchmark(OperationsPerInvoke = 32)]
    public void RepeatedWrite()
    {
        var member = typeof(FieldValueQueryBenchmarks).GetField(nameof(Text))!;
        for (int i = 0; i < 32; i++)
            member.SetValue(_targets[i], _value);
    }

    [Benchmark]
    public object? Read() => typeof(FieldValueQueryBenchmarks).GetField(nameof(Text))!.GetValue(this);

    [Benchmark]
    public void Write() => typeof(FieldValueQueryBenchmarks).GetField(nameof(Text))!.SetValue(this, _value);
}
