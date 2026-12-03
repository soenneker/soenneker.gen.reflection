using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;
using Soenneker.Gen.Reflection.Tests.Types;

[InProcess, MemoryDiagnoser]
public class ReferencedGraphBenchmarks
{
    private GeneratedTypePlan _parent = null!;
    private GeneratedTypePlan _child = null!;
    private Action<object?, object?> _assignChild = null!;
    private Action<object?, object?> _assignName = null!;
    private ConstructorInfo _parentCtor = null!;
    private ConstructorInfo _childCtor = null!;
    private PropertyInfo _childProperty = null!;
    private PropertyInfo _nameProperty = null!;

    [GlobalSetup]
    public void Setup()
    {
        _parent = GeneratedReflection.GetPlan<ComplexSourceDto>()!;
        var member = _parent.GetMember(nameof(ComplexSourceDto.NestedObject), MemberTypes.Property)!;
        _child = GeneratedReflection.GetPlan(member.ValueType)!;
        _assignChild = member.Setter!;
        _assignName = _child.GetMember(nameof(NestedObjectDto.NestedName), MemberTypes.Property)!.Setter!;

        _parentCtor = typeof(ComplexSourceDto).GetConstructor(Type.EmptyTypes)!;
        _childProperty = typeof(ComplexSourceDto).GetProperty(nameof(ComplexSourceDto.NestedObject))!;
        _childCtor = _childProperty.PropertyType.GetConstructor(Type.EmptyTypes)!;
        _nameProperty = _childProperty.PropertyType.GetProperty(nameof(NestedObjectDto.NestedName))!;
        if (Generated().NestedObject.NestedName != "sample" || Reflection().NestedObject.NestedName != "sample")
            throw new InvalidOperationException();
    }

    [Benchmark]
    public ComplexSourceDto Generated()
    {
        if (!_parent.TryCreateInstance(out var parent) || !_child.TryCreateInstance(out var child))
            throw new InvalidOperationException();
        _assignName(child, "sample");
        _assignChild(parent, child);
        return (ComplexSourceDto)parent!;
    }

    [Benchmark(Baseline = true)]
    public ComplexSourceDto Reflection()
    {
        var parent = (ComplexSourceDto)_parentCtor.Invoke(null);
        var child = _childCtor.Invoke(null);
        _nameProperty.SetValue(child, "sample");
        _childProperty.SetValue(parent, child);
        return parent;
    }
}
