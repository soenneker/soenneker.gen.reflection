using System;
using System.Collections.Generic;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class ConstructorSignatureQueryBenchmarks
{
    private Type _type = typeof(List<string>);
    private GeneratedTypePlan _plan = null!;
    private ConstructorInfo[] _constructors = null!;

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedReflection.GetPlan<List<string>>()!;
        _constructors = _type.GetConstructors();
        if (Reflection()?.GetParameters()[0].ParameterType != Generated()?.GetParameterType(0) || Generated() == null)
            throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public ConstructorInfo? Reflection() => Find(_type.GetConstructors());

    [Benchmark]
    public ConstructorInfo? HeldConstructorArray() => Find(_constructors);

    [Benchmark]
    public GeneratedCall? Generated() => _plan.GetConstructorByGenericParameter(typeof(IEnumerable<>));

    [Benchmark]
    public GeneratedCall? RuntimeType() => GeneratedReflection.GetPlan(_type)?.GetConstructorByGenericParameter(typeof(IEnumerable<>));

    private static ConstructorInfo? Find(ConstructorInfo[] constructors)
    {
        foreach (var constructor in constructors)
        {
            var parameters = constructor.GetParameters();
            if (parameters.Length == 1 && parameters[0].ParameterType.IsGenericType &&
                parameters[0].ParameterType.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                return constructor;
        }
        return null;
    }
}
