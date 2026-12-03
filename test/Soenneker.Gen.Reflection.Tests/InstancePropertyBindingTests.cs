using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class InstancePropertyBindingTests
{
    public string Failing => throw new FormatException();

    [Test]
    public void Bound_getters_match_virtual_dispatch_and_exception_types()
    {
        var descriptor = typeof(VirtualGetterProbe).GetProperty(nameof(VirtualGetterProbe.Label))!;
        var getter = GeneratedReflection.ResolveInstanceGetter(descriptor)!;
        getter(new DerivedGetterProbe()).Should().Be("derived");
        Action wrongTarget = () => getter(42);
        Action clrWrongTarget = () => descriptor.GetValue(42);
        wrongTarget.Should().ThrowExactly<TargetException>();
        clrWrongTarget.Should().ThrowExactly<TargetException>();
        Action noTarget = () => getter(null);
        noTarget.Should().ThrowExactly<TargetException>();
        var failing = GeneratedReflection.ResolveInstanceGetter(typeof(InstancePropertyBindingTests).GetProperty(nameof(Failing))!)!;
        Action read = () => failing(this);
        read.Should().ThrowExactly<TargetInvocationException>().WithInnerException<FormatException>();
    }

    [Test]
    public void Mutating_struct_getter_updates_the_original_box()
    {
        object box = new MutatingGetterProbe();
        var getter = GeneratedReflection.ResolveInstanceGetter(typeof(MutatingGetterProbe).GetProperty(nameof(MutatingGetterProbe.Next))!)!;
        getter(box).Should().Be(1);
        getter(box).Should().Be(2);
    }
}
