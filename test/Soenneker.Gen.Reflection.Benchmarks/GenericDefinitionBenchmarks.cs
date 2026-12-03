using System;
using System.Reflection;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class GenericDefinitionBenchmarks
{
    private MethodInfo _definition = null!;
    private MethodInfo _overloaded = null!;
    private MethodInfo _nested = null!;
    private readonly Type[] _nestedTypes = [typeof(string), typeof(int)];
    private MethodInfo _closed = null!;
    private GeneratedCall _call = null!;
    private readonly Type[] _types = [typeof(string)];
    private readonly object?[] _arguments = ["sample"];

    public static T Echo<T>(T value) => value;

    public static T Read<T>(T value) => value;
    public static T Read<T>(T value, int count) => value;

    public static int Map<T, U>(Dictionary<string, T[]> values) => 1;
    public static int Map<T, U>(Dictionary<string, U[]> values) => 2;

    [GlobalSetup]
    public void Setup()
    {
        _definition = typeof(GenericDefinitionBenchmarks).GetMethod(nameof(Echo))!;
        Func<string, string> read = Read<string>;
        _overloaded = read.Method.GetGenericMethodDefinition();
        if (!Equals(GeneratedOverloadBind()?.Invoke(null, _arguments), "sample")) throw new InvalidOperationException();
        Func<Dictionary<string, int[]>, int> map = Map<string, int>;
        _nested = map.Method.GetGenericMethodDefinition();
        if (!Equals(GeneratedNestedBind()?.Invoke(null, new Dictionary<string, int[]>()), 2)) throw new InvalidOperationException();
        _closed = _definition.MakeGenericMethod(_types);
        _call = GeneratedReflection.ResolveGenericCall(_definition, _types)!;
        if (!Equals(GeneratedInvoke(), ReflectionInvoke())) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Overload")]
    public MethodInfo ReflectionOverloadBind() => _overloaded.MakeGenericMethod(_types);

    [Benchmark, BenchmarkCategory("Overload")]
    public GeneratedCall? GeneratedOverloadBind() => GeneratedReflection.ResolveGenericCall(_overloaded, _types);

    [Benchmark(Baseline = true), BenchmarkCategory("Nested")]
    public MethodInfo ReflectionNestedBind() => _nested.MakeGenericMethod(_nestedTypes);

    [Benchmark, BenchmarkCategory("Nested")]
    public GeneratedCall? GeneratedNestedBind() => GeneratedReflection.ResolveGenericCall(_nested, _nestedTypes);

    [Benchmark(Baseline = true), BenchmarkCategory("Bind")]
    public MethodInfo ReflectionBind() => _definition.MakeGenericMethod(_types);

    [Benchmark, BenchmarkCategory("Bind")]
    public GeneratedCall? GeneratedBind() => GeneratedReflection.ResolveGenericCall(_definition, _types);

    [Benchmark(Baseline = true), BenchmarkCategory("Invoke")]
    public object? ReflectionInvoke() => _closed.Invoke(null, _arguments);

    [Benchmark, BenchmarkCategory("Invoke")]
    public object? GeneratedInvoke() => _call.Invoke(null, _arguments);
}
