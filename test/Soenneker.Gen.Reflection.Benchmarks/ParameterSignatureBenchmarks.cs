using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class ParameterSignatureBenchmarks
{
    private readonly Type[] _types = [typeof(string), typeof(int)];
    private ConstructorInfo _ctor = null!;
    private ParameterInfo[] _parameters = null!;
    private GeneratedCall _call = null!;

    [GlobalSetup]
    public void Setup()
    {
        _ctor = typeof(ParameterizedActivationModel).GetConstructor(_types)!;
        _parameters = _ctor.GetParameters();
        _call = GeneratedReflection.GetPlan<ParameterizedActivationModel>()!.GetConstructor(_types)!;
        if (!Reflection() || !CachedParameters() || !CompiledPlan() || !Generated()) throw new InvalidOperationException();
    }

    private bool Matches(ParameterInfo[] parameters)
    {
        if (parameters.Length != _types.Length) return false;
        for (int i = 0; i < _types.Length; i++)
            if (!ReferenceEquals(parameters[i].ParameterType, _types[i])) return false;
        return true;
    }

    [Benchmark(Baseline = true)]
    public bool Reflection() => Matches(_ctor.GetParameters());

    [Benchmark]
    public bool CachedParameters() => Matches(_parameters);

    [Benchmark]
    public bool CompiledPlan() => _call.HasParameterTypes(_types);

    [Benchmark]
    public bool LookupAndReflect() => Matches(typeof(ParameterizedActivationModel).GetConstructor([typeof(string), typeof(int)])!.GetParameters());

    [Benchmark]
    public bool Generated() => typeof(ParameterizedActivationModel).GetConstructor([typeof(string), typeof(int)])!.HasParameterTypes(_types);
}
