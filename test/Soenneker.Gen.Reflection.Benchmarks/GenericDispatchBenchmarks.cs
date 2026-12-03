using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class GenericDispatchBenchmarks
{
    private readonly GenericMethodHost _host = new();
    private Type _argument = typeof(BenchmarkModel);
    private readonly MethodInfo _definition = typeof(GenericMethodHost).GetMethod(nameof(GenericMethodHost.Identify), Type.EmptyTypes)!;
    private readonly MethodInfo _closed = typeof(GenericMethodHost).GetMethod(nameof(GenericMethodHost.Identify), Type.EmptyTypes)!.MakeGenericMethod(typeof(BenchmarkModel));
    private readonly GeneratedTypePlan _plan = GeneratedPlans.GetPlan<GenericMethodHost>()!;

    [GlobalSetup]
    public void Setup()
    {
        if (GeneratedReflection.GetGenericMethod(typeof(GenericMethodHost), nameof(GenericMethodHost.Identify), typeof(BenchmarkModel)) == null ||
            !Equals(SharedDirect(), _argument)) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public object? ConstructAndInvoke() => _definition.MakeGenericMethod(_argument).Invoke(_host, null);

    [Benchmark]
    public object? PreclosedReflection() => _closed.Invoke(_host, null);

    [Benchmark]
    public object? SharedDescriptor() => GeneratedReflection.GetGenericMethod(typeof(GenericMethodHost), nameof(GenericMethodHost.Identify), _argument)!.Invoke(_host);

    [Benchmark]
    public object? SharedDirect() => GeneratedReflection.TryInvokeGeneric(typeof(GenericMethodHost), nameof(GenericMethodHost.Identify), _argument, _host, out var result) ? result : null;

    [Benchmark]
    public object? BoundPlan() => _plan.TryInvokeGeneric(nameof(GenericMethodHost.Identify), _argument, _host, out var result) ? result : null;
}
