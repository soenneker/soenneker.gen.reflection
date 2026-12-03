using System;
using System.Reflection;
using Soenneker.Gen.Reflection;
using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

[InProcess, MemoryDiagnoser, CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class MemberEnumerationBenchmarks
{
    private bool _useLargeModel;

    [GlobalSetup]
    public void Setup()
    {
        _useLargeModel = true;
        if (GeneratedScalarCount() != ReflectionRuntimeCount()) throw new InvalidOperationException();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static PropertyInfo[] ReadProperties(Type type) => type.GetProperties();

    private Type SelectType() => _useLargeModel ? typeof(BenchmarkModel) : typeof(MemberEnumerationBenchmarks);

    [Benchmark(Baseline = true), BenchmarkCategory("Literal")]
    public int ReflectionCount() => ReadProperties(typeof(BenchmarkModel)).Length;

    [Benchmark, BenchmarkCategory("Literal")]
    public int GeneratedCount() => typeof(BenchmarkModel).GetProperties().Length;

    [Benchmark(Baseline = true), BenchmarkCategory("Runtime")]
    public int ReflectionRuntimeCount() => ReadProperties(SelectType()).Length;

    [Benchmark, BenchmarkCategory("Runtime")]
    public int GeneratedRuntimeCount() => SelectType().GetProperties().Length;

    [Benchmark, BenchmarkCategory("Runtime")]
    public int GeneratedScalarCount() => GeneratedReflection.TryGetMemberCount(SelectType(), MemberTypes.Property,
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static, out int count) ? count : -1;

}
