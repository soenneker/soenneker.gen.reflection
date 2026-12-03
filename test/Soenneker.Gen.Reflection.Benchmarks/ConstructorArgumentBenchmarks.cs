using System;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class ConstructorArgumentBenchmarks
{
    private readonly Type _type = typeof(ParameterizedActivationModel);
    private readonly object[] _arguments = ["model", 42];
    private readonly object[] _conversion = ["model", (short)42];

    private readonly Type _unknown = Type.GetType("System.Version", true)!;
    private readonly object[] _version = [1, 2];

    [GlobalSetup]
    public void Setup()
    {
        if (GeneratedPlans.GetPlan<ParameterizedActivationModel>() == null ||
            ((ParameterizedActivationModel)Runtime()!).Count != 42)
            throw new InvalidOperationException();
    }

    [Benchmark] public object? Literal() => Activator.CreateInstance(typeof(ParameterizedActivationModel), _arguments);
    [Benchmark] public object? Runtime() => Activator.CreateInstance(_type, _arguments);
    [Benchmark] public object? UnknownDefault() => Activator.CreateInstance(_unknown);
    [Benchmark] public object? UnknownArguments() => Activator.CreateInstance(_unknown, _version);
    [Benchmark] public object? WideningFallback() => Activator.CreateInstance(_type, _conversion);
}
