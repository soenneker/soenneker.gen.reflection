using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class TypePlanBenchmarks
{
    private readonly Type _type = typeof(BenchmarkModel);
    private readonly BenchmarkModel _model = new() { P31 = 42 };
    private ConstructorInfo _ctor = null!;
    private MethodInfo _method = null!;
    private GeneratedCall _compiledCtor = null!;
    private GeneratedCall _compiledMethod = null!;

    [GlobalSetup]
    public void Setup()
    {
        var plan = GeneratedReflection.GetPlan<BenchmarkModel>()!;
        _compiledCtor = plan.GetConstructor()!;
        _compiledMethod = plan.GetMethod(nameof(BenchmarkModel.ReadValue))!;
        _ctor = _type.GetConstructor(Type.EmptyTypes)!;
        _method = _type.GetMethod(nameof(BenchmarkModel.ReadValue), Type.EmptyTypes)!;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Lookup")]
    public object? ReflectionLookup() => _type.GetMethod(nameof(BenchmarkModel.ReadValue), BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public, Type.EmptyTypes);
    [Benchmark, BenchmarkCategory("Lookup")]
    public object? GeneratedLookup() => GeneratedReflection.GetPlan(_type)!.GetMethod(nameof(BenchmarkModel.ReadValue));

    [Benchmark, BenchmarkCategory("Lookup")]
    public object? LocalLookup() => GeneratedPlans.GetPlan(_type)!.GetMethod(nameof(BenchmarkModel.ReadValue));

    private readonly string _name = new string("P31".ToCharArray());
    [Benchmark(Baseline = true), BenchmarkCategory("PropertyLookup")]
    public object? ReflectionProperty() => _type.GetProperty(_name, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public);
    [Benchmark, BenchmarkCategory("PropertyLookup")]
    public object? LocalProperty() => GeneratedPlans.GetPlan(_type)!.GetMember(_name, MemberTypes.Property);
    [Benchmark(Baseline = true), BenchmarkCategory("Construction")]
    public object ReflectionConstruct() => _ctor.Invoke(null);
    [Benchmark, BenchmarkCategory("Construction")]
    public object? GeneratedConstruct() => _compiledCtor.Invoke(null);

    [Benchmark(Baseline = true), BenchmarkCategory("Invocation")]
    public object? ReflectionInvoke() => _method.Invoke(_model, null);
    [Benchmark, BenchmarkCategory("Invocation")]
    public object? GeneratedInvoke() => _compiledMethod.Invoke(_model);
}
