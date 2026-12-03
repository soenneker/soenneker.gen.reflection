using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class RuntimeSignatureBenchmarks
{
    [Params(false, true)]
    public bool UseString { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        if (Generated() != Reflection()) throw new InvalidOperationException();
    }

    [Benchmark]
    public Type Generated()
    {
        Type owner = UseString ? typeof(Action<string, long>) : typeof(Action<int, long>);
        return owner.GetMethod("Invoke")!.GetParameterType(0);
    }

    [Benchmark(Baseline = true)]
    public Type Reflection()
    {
        Type owner = UseString ? typeof(Action<string, long>) : typeof(Action<int, long>);
        return ReadFirst(owner.GetMethod("Invoke")!);
    }

    private static Type ReadFirst(MethodInfo method) => method.GetParameters()[0].ParameterType;
}
