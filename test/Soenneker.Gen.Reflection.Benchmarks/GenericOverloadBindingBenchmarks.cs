using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class GenericOverloadBindingBenchmarks
{
    private readonly object?[] _arguments = ["sample"];
    private MethodInfo _method = null!;
    private GeneratedCall _bound = null!;

    public static string Read<T>(T value) => "generic";
    public static string Read<T>(int value) => "integer";

    [GlobalSetup]
    public void Setup()
    {
        _ = GeneratedReflection.GetPlan<GenericOverloadBindingBenchmarks>();
        Func<string, string> read = Read<string>;
        _method = read.Method;
        _bound = Bind()!;
        if (!Equals(BoundInvoke(), ReflectionInvoke()) || _bound == null) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public object? ReflectionInvoke() => _method.Invoke(null, _arguments);

    [Benchmark]
    public object? BoundInvoke() => _bound.Invoke(null, _arguments);

    [Benchmark]
    public GeneratedCall? Bind() => GeneratedReflection.ResolveCall(_method);
}
