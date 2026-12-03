using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;
using Soenneker.Gen.Reflection.Tests.Types;

[InProcess, MemoryDiagnoser]
public class ReferencedModelBenchmarks
{
    private readonly Type _modelType = typeof(ExternalProjectDto);
    private readonly object[] _models = new object[32];

    [GlobalSetup]
    public void Setup()
    {
        FromRuntimePlan();
        Verify();
        Generated();
        Verify();
        Reflection();
        Verify();
    }

    private void Verify()
    {
        foreach (object model in _models)
            if (((ExternalProjectDto)model).Id != "sample") throw new InvalidOperationException();
    }

    [Benchmark(OperationsPerInvoke = 32)]
    public void FromRuntimePlan()
    {
        var plan = GeneratedReflection.GetPlan(_modelType)!;
        var setter = plan.GetMember(nameof(ExternalProjectDto.Id), MemberTypes.Property)!.Setter!;
        for (int i = 0; i < _models.Length; i++)
        {
            if (!plan.TryCreateInstance(out object? model)) throw new InvalidOperationException();
            setter(model, "sample");
            _models[i] = model!;
        }
    }

    [Benchmark(OperationsPerInvoke = 32)]
    public void Generated()
    {
        var ctor = typeof(ExternalProjectDto).GetConstructor(Type.EmptyTypes)!;
        var id = typeof(ExternalProjectDto).GetProperty(nameof(ExternalProjectDto.Id))!;
        for (int i = 0; i < _models.Length; i++)
        {
            object model = ctor.Invoke(null);
            id.SetValue(model, "sample");
            _models[i] = model;
        }
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = 32)]
    public void Reflection() => Populate(typeof(ExternalProjectDto).GetConstructor(Type.EmptyTypes)!,
        typeof(ExternalProjectDto).GetProperty(nameof(ExternalProjectDto.Id))!);

    private void Populate(ConstructorInfo ctor, PropertyInfo id)
    {
        for (int i = 0; i < _models.Length; i++)
        {
            object model = ctor.Invoke(null);
            id.SetValue(model, "sample");
            _models[i] = model;
        }
    }
}
