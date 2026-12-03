using System;
using System.Reflection;
using System.Linq;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class AttributeReadTests
{
    public static int Sum(int first, [RepeatableMarker(3)] int second) => first + second;

    [Test]
    public void Explicit_non_generic_overload_distinguishes_method_parameter_and_return_attributes()
    {
        var method = typeof(HiddenModel).GetMethod(nameof(HiddenModel.Echo), 0, [typeof(string)])!;
        method.GetCustomAttribute<PlanMarkerAttribute>()!.Values.Should().Equal(1);
        method.ReturnParameter.GetCustomAttribute<PlanMarkerAttribute>()!.Values.Should().Equal(2);
        method.GetParameters()[0].GetCustomAttributes<PlanMarkerAttribute>().Single().Values.Should().Equal(3);
    }

    [Test]
    public void Signature_lookups_preserve_binder_widening_and_parameter_counts()
    {
        var exact = typeof(MethodInvokeTarget).GetMethod(nameof(MethodInvokeTarget.Choose), [typeof(int)])!;
        exact.ReturnParameter.GetCustomAttribute<RepeatableMarkerAttribute>()!.Value.Should().Be(27);
        typeof(MethodInvokeTarget).GetMethod(nameof(MethodInvokeTarget.Choose), [typeof(short)])!
            .ReturnParameter.GetCustomAttribute<RepeatableMarkerAttribute>()!.Value.Should().Be(27);
        typeof(MethodInvokeTarget).GetMethod(nameof(MethodInvokeTarget.Choose), [typeof(string)])!
            .GetParameters().Length.Should().Be(1);
    }

    [Test]
    public void Method_parameter_reads_use_the_selected_parameter()
    {
        var method = typeof(AttributeReadTests).GetMethod(nameof(Sum))!;
        method.GetParameters()[1].GetCustomAttribute<RepeatableMarkerAttribute>()!.Value.Should().Be(3);
    }

    [Test]
    public void Constructor_and_parameter_attributes_follow_the_selected_overload()
    {
        var ctor = typeof(InvokeConstructorModel).GetConstructor([typeof(int)])!;
        ctor.GetCustomAttribute<RepeatableMarkerAttribute>()!.Value.Should().Be(8);
        ctor.GetParameters()[0].GetCustomAttributes<RepeatableMarkerAttribute>().Single().Value.Should().Be(9);
        typeof(InvokeConstructorModel).GetConstructor([typeof(string)])!.GetParameters()[0]
            .GetCustomAttribute<RepeatableMarkerAttribute>().Should().BeNull();
        typeof(InvokeConstructorModel).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, [typeof(long)])!
            .GetCustomAttribute<RepeatableMarkerAttribute>()!.Value.Should().Be(10);
    }

    [Test]
    public void Member_lookups_preserve_override_attributes_and_local_descriptor_binding()
    {
        var method = typeof(AttributeDerivedModel).GetMethod(nameof(AttributeDerivedModel.Read))!;
        method.GetCustomAttributes<RepeatableMarkerAttribute>().Select(a => a.Value).Should().Equal(7, 2);
        method.GetCustomAttribute<RepeatableMarkerAttribute>(false)!.Value.Should().Be(7);
        typeof(AttributeDerivedModel).GetProperty(nameof(AttributeDerivedModel.Count))!
            .GetCustomAttribute<RepeatableMarkerAttribute>()!.Value.Should().Be(3);
        typeof(AttributeDerivedModel).GetEvent(nameof(AttributeDerivedModel.Changed))!
            .GetCustomAttribute<RepeatableMarkerAttribute>()!.Value.Should().Be(4);
        typeof(AttributeDerivedModel).GetField(nameof(AttributeBaseModel.Limit), BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy)!
            .GetCustomAttribute<RepeatableMarkerAttribute>().Should().BeNull();
    }

    [Test]
    public void Type_reads_materialize_each_attribute_and_preserve_inheritance_and_ambiguity()
    {
        var first = typeof(AttributePresenceLeaf).GetCustomAttribute<RepeatableMarkerAttribute>();
        var next = typeof(AttributePresenceLeaf).GetCustomAttribute<RepeatableMarkerAttribute>();
        first!.Value.Should().Be(1);
        first.Should().NotBeSameAs(next);
        typeof(AttributePresenceLeaf).GetCustomAttribute<RepeatableMarkerAttribute>(false).Should().BeNull();
        Action ambiguous = () => typeof(AttributeDerivedModel).GetCustomAttribute<RepeatableMarkerAttribute>();
        ambiguous.Should().ThrowExactly<AmbiguousMatchException>();
    }

    [Test]
    public void Named_properties_and_array_arguments_are_materialized_per_read()
    {
        var first = typeof(PlanTestModel).GetCustomAttributes<PlanMarkerAttribute>(false).Single();
        first.Day.Should().Be(DayOfWeek.Friday);
        first.Values[0] = 99;
        typeof(PlanTestModel).GetCustomAttribute<PlanMarkerAttribute>()!.Values.Should().Equal(1, 2);
    }

    [Test]
    public void Repeated_reads_return_fresh_attributes_in_CLR_order()
    {
        static RepeatableMarkerAttribute[] Read(bool inherit) =>
            (RepeatableMarkerAttribute[])typeof(AttributeDerivedModel).GetCustomAttributes<RepeatableMarkerAttribute>(inherit);
        var direct = Read(false);
        direct.Select(a => a.Value).Should().Equal(5, 6);
        var inherited = Read(true);
        inherited.Select(a => a.Value).Should().Equal(5, 6, 1);
        direct[0].Should().NotBeSameAs(inherited[0]);
        inherited[0] = inherited[2];
        Read(true)[0].Value.Should().Be(5);
    }

    [Test]
    public void Runtime_inheritance_flag_keeps_both_results()
    {
        static RepeatableMarkerAttribute? Read(bool inherit) =>
            typeof(AttributePresenceLeaf).GetCustomAttribute<RepeatableMarkerAttribute>(inherit);
        Read(true)!.Value.Should().Be(1);
        Read(false).Should().BeNull();
    }
}
