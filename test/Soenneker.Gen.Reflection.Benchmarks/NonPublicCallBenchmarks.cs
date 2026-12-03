using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class NonPublicCallBenchmarks
{
    private readonly object _name = "sample";
    private readonly object _value = 7;
    private readonly object?[] _arguments = ["sample", 7];
    private ConstructorInfo _constructor = null!;
    private GeneratedTypePlan _plan = null!;
    private GeneratedCall _call = null!;

    [GlobalSetup]
    public void Setup()
    {
        _constructor = typeof(PrivateCallModel).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
            null, [typeof(string), typeof(int)], null)!;
        _plan = GeneratedReflection.GetPlan<PrivateCallModel>()!;
        _call = _plan.ResolveCall(_constructor, includeNonPublic: true)!;
        if (((PrivateCallModel)GeneratedFixedArity()).Result != 13)
            throw new InvalidOperationException();
    }

    [Benchmark]
    public object BindAndInvoke() => _plan.ResolveCall(_constructor, includeNonPublic: true)!.Invoke(null, _name, _value)!;

    [Benchmark(Baseline = true)]
    public object ReflectionReusedArray() => _constructor.Invoke(_arguments);

    [Benchmark]
    public object ReflectionFreshArray() => _constructor.Invoke([_name, _value]);

    [Benchmark]
    public object GeneratedReusedArray() => _call.Invoke(null, _arguments)!;

    [Benchmark]
    public object GeneratedFixedArity() => _call.Invoke(null, _name, _value)!;
}
