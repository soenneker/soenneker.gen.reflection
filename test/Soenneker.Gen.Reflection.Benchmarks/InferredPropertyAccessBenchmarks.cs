using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class InferredPropertyAccessBenchmarks
{
    public string? Text { get; set; }
    private readonly InferredPropertyAccessBenchmarks[] _targets = new InferredPropertyAccessBenchmarks[32];

    [GlobalSetup]
    public void Setup()
    {
        for (int i = 0; i < _targets.Length; i++) _targets[i] = new();
        Generated();
        if (_targets[31].Text != "sample") throw new InvalidOperationException();
    }

    [Benchmark(OperationsPerInvoke = 32)]
    public void Generated()
    {
        var property = _targets[0].GetType().GetProperty(nameof(Text))!;
        foreach (var target in _targets) property.SetValue(target, "sample");
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = 32)]
    public void Reflection() => Assign(_targets[0].GetType().GetProperty(nameof(Text))!);

    private void Assign(PropertyInfo property)
    {
        foreach (var target in _targets) property.SetValue(target, "sample");
    }
}
