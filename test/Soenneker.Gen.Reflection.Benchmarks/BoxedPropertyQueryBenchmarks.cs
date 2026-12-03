using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class BoxedPropertyQueryBenchmarks
{
    private readonly object[] _targets = new object[32];

    [GlobalSetup]
    public void Setup()
    {
        for (int i = 0; i < _targets.Length; i++) _targets[i] = new BoxedPropertyTarget();
        Generated();
        if (((BoxedPropertyTarget)_targets[31]).Text != "sample") throw new InvalidOperationException();
    }

    [Benchmark(OperationsPerInvoke = 32)]
    public void Generated()
    {
        var property = typeof(BoxedPropertyTarget).GetProperty(nameof(BoxedPropertyTarget.Text))!;
        foreach (object target in _targets) property.SetValue(target, "sample");
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = 32)]
    public void Reflection() => SetValues(typeof(BoxedPropertyTarget).GetProperty(nameof(BoxedPropertyTarget.Text))!);

    private void SetValues(PropertyInfo property)
    {
        foreach (object target in _targets) property.SetValue(target, "sample");
    }
}
