using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class ParameterQueryTests
{
    public static void ByReference(ref long value) => value++;

    [Test]
    public void Runtime_selected_members_expose_the_selected_signature()
    {
        foreach (bool first in new[] { true, false })
        {
            Type delegateType = first ? typeof(Action<int>) : typeof(Func<string, long, int>);
            var method = delegateType.GetMethod("Invoke")!;
            Type[] expected = first ? [typeof(int)] : [typeof(string), typeof(long)];
            method.GetParameterCount().Should().Be(expected.Length);
            method.GetParameters().LongLength.Should().Be(expected.Length);
            method.GetParameterType(0).Should().Be(expected[0]);
            method.HasParameterTypes(expected).Should().BeTrue();
            var copy = method.GetParameterTypes();
            copy[0] = typeof(Guid);
            method.GetParameterTypes().Should().Equal(expected);

            Type owner = first ? typeof(PropertyAccessProbe) : typeof(MutablePropertyStruct);
            var indexer = owner.GetProperty("Item")!;
            indexer.GetIndexParameters().Length.Should().Be(first ? 2 : 1);
            indexer.GetParameterName(0).Should().Be(first ? "x" : "index");
            indexer.HasParameterTypes(typeof(int)).Should().Be(!first);
            Action outside = () => indexer.GetParameterType(2);
            outside.Should().ThrowExactly<IndexOutOfRangeException>();

            Type constructorOwner = first ? typeof(InvokeConstructorModel) : typeof(System.Text.StringBuilder);
            var constructor = constructorOwner.GetConstructor([typeof(string)])!;
            constructor.GetParameterName(0).Should().Be(constructor.GetParameters()[0].Name);
            constructor.GetParameterType(0).Should().Be(typeof(string));
        }
    }

    [Test]
    public void Closed_delegate_invoke_signatures_use_the_substituted_parameter_types()
    {
        var invoke = typeof(Func<string, long, int>).GetMethod("Invoke", BindingFlags.Public | BindingFlags.Instance)!;
        invoke.GetParameterTypes().Should().Equal(typeof(string), typeof(long));
        invoke.GetParameterCount().Should().Be(2);
        invoke.GetParameterType(1).Should().Be(typeof(long));
        invoke.HasParameterTypes(typeof(string), typeof(long)).Should().BeTrue();
        typeof(Action).GetMethod("Invoke")!.GetParameterTypes().Should().BeEmpty();
    }

    [Test]
    public void Signature_arrays_preserve_exact_types_and_independent_mutation()
    {
        var property = typeof(IndexerTestModel).GetProperty("Cell", typeof(int), [typeof(int), typeof(int)])!;
        var first = property.GetParameterTypes();
        first.Should().Equal(typeof(int), typeof(int));
        first[0] = typeof(string);
        property.GetParameterTypes().Should().Equal(typeof(int), typeof(int));
        property.GetParameterType(0).Should().Be(typeof(int));
        typeof(ParameterQueryTests).GetMethod(nameof(ByReference))!.GetParameterTypes().Should().Equal(typeof(long).MakeByRefType());
        typeof(InvokeConstructorModel).GetConstructor([typeof(bool)])!.GetParameterTypes().Should().Equal(typeof(bool));
        typeof(IndexerTestModel).GetProperty("Value")!.GetParameterTypes().Should().BeEmpty();
        static Type[] Runtime(PropertyInfo descriptor) => descriptor.GetParameterTypes();
        Runtime(property).Should().Equal(typeof(int), typeof(int));
    }

    [Test]
    public void Signature_match_requires_identical_types_and_positions()
    {
        var indexer = typeof(PropertyAccessProbe).GetProperty("Item")!;
        indexer.HasParameterTypes(typeof(int), typeof(string)).Should().BeTrue();
        indexer.HasParameterTypes(typeof(string), typeof(int)).Should().BeFalse();
        indexer.HasParameterTypes(typeof(int)).Should().BeFalse();
        var method = typeof(ParameterQueryTests).GetMethod(nameof(ByReference))!;
        method.HasParameterTypes(typeof(long)).Should().BeFalse();
        method.HasParameterTypes(typeof(long).MakeByRefType()).Should().BeTrue();
        var ctor = typeof(InvokeConstructorModel).GetConstructor([typeof(string)])!;
        ctor.HasParameterTypes(new TypeDelegator(typeof(string))).Should().BeFalse();
        static bool RuntimeMatch(MethodBase member, Type[] types) => member.HasParameterTypes(types);
        RuntimeMatch(ctor, [typeof(string)]).Should().BeTrue();
        var compiled = GeneratedReflection.GetPlan<InvokeConstructorModel>()!.GetConstructor(typeof(string))!;
        compiled.HasParameterTypes(typeof(string)).Should().BeTrue();
        compiled.HasParameterTypes(typeof(object)).Should().BeFalse();
        Action missing = () => ctor.HasParameterTypes(null!);
        missing.Should().ThrowExactly<ArgumentNullException>();
    }

    [Test]
    public void Read_signature_values_for_constructors_methods_and_indexers()
    {
        var ctor = typeof(InvokeConstructorModel).GetConstructor([typeof(string)])!;
        ctor.GetParameterCount().Should().Be(1);
        ctor.GetParameterType(0).Should().Be(typeof(string));
        ctor.GetParameters().LongLength.Should().Be(1);
        var property = typeof(PropertyAccessProbe).GetProperty("Item")!;
        property.GetIndexParameters().Length.Should().Be(2);
        property.GetParameterCount().Should().Be(2);
        for (int i = 0; i < 2; i++)
            property.GetParameterType(i).Should().Be(i == 0 ? typeof(int) : typeof(string));
        Action outside = () => property.GetParameterType(2);
        outside.Should().ThrowExactly<IndexOutOfRangeException>();
        typeof(ParameterQueryTests).GetMethod(nameof(ByReference))!.GetParameterType(0).Should().Be(typeof(long).MakeByRefType());
    }

    [Test]
    public void A_descriptor_supplied_at_runtime_uses_its_actual_signature()
    {
        static Type Read(MethodBase member) => member.GetParameterType(0);
        Read(typeof(InvokeConstructorModel).GetConstructor([typeof(bool)])!).Should().Be(typeof(bool));
    }
}
