using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class PropertySetterBindingTests
{
    public static string? StaticText { get; set; }
    public int InitOnly { get; init; }

    [Test]
    public void Updates_boxed_values_and_respects_overridden_setters()
    {
        var set = GeneratedReflection.ResolveSetter(typeof(MutatingGetterProbe).GetProperty(nameof(MutatingGetterProbe.Value))!)!;
        object box = new MutatingGetterProbe();
        set(box, 41);
        ((MutatingGetterProbe)box).Value.Should().Be(41);

        var virtualSet = GeneratedReflection.ResolveSetter(typeof(VirtualGetterProbe).GetProperty(nameof(VirtualGetterProbe.Count))!)!;
        var derived = new DerivedGetterProbe();
        virtualSet(derived, 7);
        derived.Count.Should().Be(8);
        GeneratedReflection.ResolveSetter(typeof(PropertySetterBindingTests).GetProperty(nameof(InitOnly))!).Should().BeNull();
    }

    [Test]
    public void Bound_writes_preserve_conversions_nulls_and_exception_boundaries()
    {
        var property = typeof(PropertyAccessProbe).GetProperty(nameof(PropertyAccessProbe.Number))!;
        var set = GeneratedReflection.ResolveSetter(property)!;
        var model = new PropertyAccessProbe();
        var expected = new PropertyAccessProbe();
        foreach (object? value in new object?[] { 7, (short)18, null })
        {
            property.SetValue(expected, value);
            set(model, value);
            model.Number.Should().Be(expected.Number);
        }
        Action wrongValue = () => set(model, "bad");
        wrongValue.Should().ThrowExactly<ArgumentException>();
        Action wrongTarget = () => set("bad", 1);
        wrongTarget.Should().ThrowExactly<TargetException>();

        var throwing = GeneratedReflection.ResolveSetter(typeof(PropertyAccessProbe).GetProperty(nameof(PropertyAccessProbe.Throws))!)!;
        Action write = () => throwing(model, "value");
        write.Should().ThrowExactly<TargetInvocationException>().WithInnerException<InvalidOperationException>();
        GeneratedReflection.ResolveSetter(typeof(PropertyAccessProbe).GetProperty("Item")!).Should().BeNull();
    }

    [Test]
    public void Static_setters_ignore_target_and_nullable_setters_accept_null()
    {
        var staticSetter = GeneratedReflection.ResolveSetter(typeof(PropertySetterBindingTests).GetProperty(nameof(StaticText))!)!;
        staticSetter(42, "changed");
        StaticText.Should().Be("changed");
        var set = GeneratedReflection.ResolveSetter(typeof(PropertyAccessProbe).GetProperty(nameof(PropertyAccessProbe.Optional))!)!;
        var model = new PropertyAccessProbe();
        set(model, 7);
        model.Optional.Should().Be(7);
        set(model, null);
        model.Optional.Should().BeNull();
    }
}
