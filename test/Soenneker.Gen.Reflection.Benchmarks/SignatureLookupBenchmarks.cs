using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory), CategoriesColumn]
public class SignatureLookupBenchmarks
{
    private readonly Type _type = typeof(string);
    private readonly Type[] _signature = { typeof(string), typeof(int), typeof(int), typeof(StringComparison) };
    private GeneratedTypePlan _plan = null!;

    private readonly object?[] _arguments = { "needle", 0, 12, StringComparison.Ordinal };
    private MethodInfo _method = null!;
    private GeneratedCall _call = null!;

    [GlobalSetup]
    public void Setup()
    {
        _plan = GeneratedPlans.GetPlan<string>()!;
        _call = _plan.GetMethod("IndexOf", _signature) ?? throw new InvalidOperationException();
        _method = ReflectionWithReusedArray() ?? throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Lookup")]
    public MethodInfo? ReflectionWithReusedArray() =>
        _type.GetMethod("IndexOf", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly | BindingFlags.ExactBinding, _signature);

    [Benchmark, BenchmarkCategory("Lookup")]
    public GeneratedCall? GeneratedWithReusedArray() => _plan.GetMethod("IndexOf", _signature);

    [Benchmark, BenchmarkCategory("Lookup")]
    public GeneratedCall? GeneratedWithFourTypes() =>
        _plan.GetMethod("IndexOf", _signature[0], _signature[1], _signature[2], _signature[3]);

    [Benchmark(Baseline = true), BenchmarkCategory("Invoke")]
    public object? ReflectionInvoke() => _method.Invoke("find needle!", _arguments);

    [Benchmark, BenchmarkCategory("Invoke")]
    public object? GeneratedInvokeArray() => _call.Invoke("find needle!", _arguments);

    [Benchmark, BenchmarkCategory("Invoke")]
    public object? GeneratedInvokeFour() => _call.Invoke("find needle!", _arguments[0], _arguments[1], _arguments[2], _arguments[3]);
}
