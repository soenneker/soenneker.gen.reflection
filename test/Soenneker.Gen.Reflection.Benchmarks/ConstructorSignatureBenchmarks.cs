using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class ConstructorSignatureBenchmarks
{
    private readonly Type _model = typeof(ParameterizedActivationModel);
    private readonly Type[] _signature = [typeof(string), typeof(int)];
    private GeneratedTypePlan _plan = null!;

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedReflection.GetPlan<ParameterizedActivationModel>()!;
        if (!Reflection() || !HeldPlan() || !RuntimeType()) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public bool Reflection() => _model.GetConstructor(BindingFlags.Public | BindingFlags.Instance | BindingFlags.ExactBinding,
        null, _signature, null) != null;

    [Benchmark]
    public bool RuntimeType() => GeneratedReflection.GetPlan(_model)?.HasPublicConstructor(_signature) == true;

    [Benchmark]
    public bool HeldPlan() => _plan.HasPublicConstructor(_signature) == true;
}
