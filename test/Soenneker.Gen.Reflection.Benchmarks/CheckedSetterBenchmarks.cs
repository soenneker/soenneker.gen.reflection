using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class CheckedSetterBenchmarks
{
    private readonly BenchmarkModel _model = new();
    private readonly PropertyInfo _property = typeof(BenchmarkModel).GetProperty(nameof(BenchmarkModel.P0))!;
    private readonly GeneratedDataMember _member = GeneratedPlans.GetPlan<BenchmarkModel>()!.GetMember(nameof(BenchmarkModel.P0), MemberTypes.Property)!;
    private readonly object _value = 42;
    private Func<object?, object?, bool> _checked = null!;

    [GlobalSetup]
    public void Setup()
    {
        _checked = GeneratedMemberAccessors.ResolveWithCheckedSetter(_property).CheckedSetter!;
        if (!_checked(_model, _value) || _checked(_model, 7L) || _model.P0 != 42)
            throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public void Reflection()
    {
        if (_property.PropertyType.IsInstanceOfType(_value))
            _property.SetValue(_model, _value);
    }

    [Benchmark]
    public void GeneratedWithRuntimeCheck()
    {
        if (_member.ValueType.IsInstanceOfType(_value))
            _member.Setter!(_model, _value);
    }

    [Benchmark]
    public bool GeneratedCheckedSetter() => _checked(_model, _value);
}
