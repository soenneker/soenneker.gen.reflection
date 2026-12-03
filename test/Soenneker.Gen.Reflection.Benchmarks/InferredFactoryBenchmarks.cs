using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class InferredFactoryBenchmarks
{
    private readonly Type _type = typeof(InferredFactoryModel);
    private readonly object[] _arguments = [42];
    private ConstructorInfo _constructor = null!;

    [GlobalSetup]
    public void Setup()
    {
        _constructor = _type.GetConstructor([typeof(int)])!;
        if (((InferredFactoryModel)WithArguments()!).Value != 42) throw new InvalidOperationException();
    }

    [Benchmark]
    public object? Parameterless() => Activator.CreateInstance(_type);

    [Benchmark]
    public object? WithArguments() => Activator.CreateInstance(_type, _arguments);

    [Benchmark]
    public object? PreselectedConstructor() => _constructor.Invoke(_arguments);
}
