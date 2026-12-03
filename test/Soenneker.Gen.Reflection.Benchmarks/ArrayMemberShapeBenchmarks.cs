using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class ArrayMemberShapeBenchmarks
{
    public int[][][]? Items { get; set; }

    private readonly PropertyInfo _property = typeof(ArrayMemberShapeBenchmarks).GetProperty(nameof(Items))!;
    private GeneratedArrayDataMember _member = null!;

    [GlobalSetup]
    public void Setup()
    {
        _member = (GeneratedArrayDataMember)GeneratedReflection.GetPlan<ArrayMemberShapeBenchmarks>()!
            .GetMember(nameof(Items), MemberTypes.Property)!;
        if (Generated() != Reflection()) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public Type Reflection()
    {
        Type type = _property.PropertyType;
        while (type.IsArray) type = type.GetElementType()!;
        return type;
    }

    [Benchmark]
    public Type Generated() => _member.InnermostElementType;
}
