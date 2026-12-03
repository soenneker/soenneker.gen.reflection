using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

using Soenneker.Gen.Reflection;

[InProcess]
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class PropertyBenchmarks
{
    private readonly BenchmarkModel _model = new() { P31 = 42 };
    private TypeInfoGen _metadata;
    private PropertyInfoGen _property;
    private PropertyInfo _runtimeProperty = null!;
    private Func<BenchmarkModel, int> _getter = null!;
    private Func<BenchmarkModel, int> _runtimeGetter = null!;
    private string _name = null!;
    private readonly Type _type = typeof(BenchmarkModel);

    private readonly object _runtimeInstance;
    private readonly string _runtimeName = nameof(BenchmarkModel.Unobserved);
    public PropertyBenchmarks() => _runtimeInstance = _model;

    [GlobalSetup]
    public void Setup()
    {
        _metadata = _model.GetTypeGen();
        _name = new string("P31".ToCharArray());
        _property = _metadata.GetProperty(_name)!.Value;
        _runtimeProperty = _type.GetProperty(_name)!;
        _getter = _property.GetGetter<BenchmarkModel, int>();
        _runtimeGetter = _runtimeProperty.GetMethod!.CreateDelegate<Func<BenchmarkModel, int>>();
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Read")]
    public object? ReflectionRead() => _runtimeProperty.GetValue(_model);
    [Benchmark, BenchmarkCategory("Read")]
    public object? GeneratedObjectRead() => _property.GetValue(_model);
    [Benchmark, BenchmarkCategory("Read")]
    public int GeneratedTypedRead() => _getter(_model);
    [Benchmark, BenchmarkCategory("Read")]
    public int ReflectionDelegateRead() => _runtimeGetter(_model);
    [Benchmark(Baseline = true), BenchmarkCategory("LookupAndRead")]
    public object? ReflectionLookupAndRead() => _type.GetProperty(_name)!.GetValue(_model);
    [Benchmark, BenchmarkCategory("LookupAndRead")]
    public object? GeneratedLookupAndRead() => _metadata.GetProperty(_name)!.Value.GetValue(_model);
    [Benchmark(Baseline = true), BenchmarkCategory("NamedRead")]
    public int ReflectionNamedRead() => (int)_model.GetType().GetProperty(nameof(BenchmarkModel.P31))!.GetValue(_model)!;
    [Benchmark, BenchmarkCategory("NamedRead")]
    public int GeneratedNamedRead() => _model.ReadPropertyGen<int>(nameof(BenchmarkModel.P31));
    [Benchmark, BenchmarkCategory("NamedRead")]
    public int DirectRead() => _model.P31;
    [Benchmark(Baseline = true), BenchmarkCategory("NamedWrite")]
    public void ReflectionNamedWrite() => _model.GetType().GetProperty(nameof(BenchmarkModel.P31))!.SetValue(_model, 42);
    [Benchmark, BenchmarkCategory("NamedWrite")]
    public void GeneratedNamedWrite() => _model.WritePropertyGen(nameof(BenchmarkModel.P31), 42);
    [Benchmark(Baseline = true), BenchmarkCategory("Field")]
    public int ReflectionField() => (int)_model.GetType().GetField(nameof(BenchmarkModel.Field))!.GetValue(_model)!;
    [Benchmark, BenchmarkCategory("Field")]
    public int GeneratedField() => _model.ReadFieldGen<int>(nameof(BenchmarkModel.Field));

    [Benchmark(Baseline = true), BenchmarkCategory("Invoke")]
    public object? ReflectionInvoke() => _model.GetType().GetMethod(nameof(BenchmarkModel.ReadValue))!.Invoke(_model, null);
    [Benchmark, BenchmarkCategory("Invoke")]
    public object? GeneratedInvoke() => _model.InvokeMethodGen(nameof(BenchmarkModel.ReadValue));

    [Benchmark(Baseline = true), BenchmarkCategory("Fallback")]
    public int ReflectionFallback() => (int)_runtimeInstance.GetType().GetProperty(_runtimeName)!.GetValue(_runtimeInstance)!;
    [Benchmark, BenchmarkCategory("Fallback")]
    public int GeneratedFallback() => _runtimeInstance.ReadPropertyGen<int>(_runtimeName);
    [Benchmark(Baseline = true), BenchmarkCategory("Missing")]
    public PropertyInfo? ReflectionMissing() => _type.GetProperty("Missing");
    [Benchmark, BenchmarkCategory("Missing")]
    public PropertyInfoGen? GeneratedMissing() => _metadata.GetProperty("Missing");
}
