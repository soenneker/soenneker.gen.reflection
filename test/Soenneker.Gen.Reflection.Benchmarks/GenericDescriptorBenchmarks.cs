using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class GenericDescriptorBenchmarks
{
    private readonly object?[] _arguments = ["value"];
    private MethodInfo _method = null!;
    private GeneratedCall _bound = null!;

    public static T Identity<T>(T value) => value;

    [GlobalSetup]
    public void Setup()
    {
        _ = GeneratedReflection.GetPlan<GenericDescriptorBenchmarks>();
        Func<string, string> identity = Identity<string>;
        _method = identity.Method;
        _bound = GeneratedReflection.ResolveCall(_method)!;
        if (!ReferenceEquals(_bound.Invoke(null, _arguments), _arguments[0])) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public object? ReflectionInvoke() => _method.Invoke(null, _arguments);

    [Benchmark]
    public object? BoundInvoke() => _bound.Invoke(null, _arguments);

    [Benchmark]
    public GeneratedCall? Bind() => GeneratedReflection.ResolveCall(_method);
}
