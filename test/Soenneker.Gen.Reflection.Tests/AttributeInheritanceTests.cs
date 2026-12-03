using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class AttributeInheritanceTests
{
    [Test]
    public void Runtime_attribute_queries_preserve_inheritance_and_virtual_dispatch()
    {
        Type[] types = [typeof(AttributeBaseModel), typeof(AttributePresenceLeaf), typeof(PlanMarkerAttribute), new TypeDelegator(typeof(AttributeBaseModel))];
        Type[] filters = [typeof(RepeatableMarkerAttribute), typeof(PlanMarkerAttribute), typeof(DescriptionAttribute)];
        Func<MemberInfo, Type, bool, bool> original = Attribute.IsDefined;
        foreach (var type in types)
        {
            Func<Type, bool, bool> instance = type.IsDefined;
            foreach (bool inherit in new[] { true, false })
            {
                foreach (var filter in filters)
                    Attribute.IsDefined(type, filter, inherit).Should().Be(original(type, filter, inherit));

                bool expected = original(type, typeof(RepeatableMarkerAttribute), inherit);
                Attribute.IsDefined(type, typeof(RepeatableMarkerAttribute), inherit).Should().Be(expected);
                CustomAttributeExtensions.IsDefined(type, typeof(RepeatableMarkerAttribute), inherit).Should().Be(expected);
                type.IsDefined(typeof(RepeatableMarkerAttribute), inherit).Should().Be(instance(typeof(RepeatableMarkerAttribute), inherit));
            }
        }
    }

    [Test]
    public void Field_modifiers_and_declaring_types_match_the_emitted_metadata()
    {
        var plan = GeneratedPlans.GetPlan<AttributeBaseModel>()!;
        foreach (string name in new[] { "Label", "Price", "Limit" })
        {
            var generated = plan.GetMember(name, MemberTypes.Field)!;
            var runtime = typeof(AttributeBaseModel).GetField(name)!;
            generated.DeclaringType.Should().Be(runtime.DeclaringType);
            generated.IsLiteral.Should().Be(runtime.IsLiteral);
            generated.IsInitOnly.Should().Be(runtime.IsInitOnly);
        }
        GeneratedPlans.GetPlan<AttributeDerivedModel>()!.GetMethod("Read")!.DeclaringType.Should().Be(typeof(AttributeDerivedModel));
    }

    [Test]
    public void Compiled_attributes_follow_type_and_override_chains()
    {
        var plan = GeneratedPlans.GetPlan<AttributeDerivedModel>()!;
        var type = typeof(AttributeDerivedModel);
        Compare(plan, type);
        Compare(plan.GetMethod("Read")!, type.GetMethod("Read")!);
        Compare(plan.GetMember("Count", MemberTypes.Property)!, type.GetProperty("Count")!);
        Compare(plan.Events.Single(e => e.Name == "Changed"), type.GetEvent("Changed")!);
        plan.GetCustomAttribute<DescriptionAttribute>(true)!.Description.Should().Be("derived");
        plan.IsDefined<ObsoleteTestMarkerAttribute>(true).Should().BeFalse();
        Action ambiguous = () => plan.GetCustomAttribute<RepeatableMarkerAttribute>(true);
        ambiguous.Should().Throw<AmbiguousMatchException>();
    }

    [Test]
    public void Literal_attribute_checks_preserve_inheritance_and_argument_binding()
    {
        foreach (bool inherit in new[] { false, true })
        {
            Attribute.IsDefined(inherit: inherit, attributeType: typeof(RepeatableMarkerAttribute), element: typeof(AttributePresenceLeaf))
                .Should().Be(inherit);
            typeof(AttributePresenceLeaf).IsDefined(typeof(ObsoleteTestMarkerAttribute), inherit).Should().BeFalse();
            typeof(AttributeBaseModel).IsDefined(typeof(RepeatableMarkerAttribute), inherit).Should().BeTrue();
        }
        Attribute.IsDefined(typeof(AttributePresenceLeaf), typeof(RepeatableMarkerAttribute)).Should().BeTrue();
        typeof(AttributePresenceLeaf).IsDefined(typeof(RepeatableMarkerAttribute)).Should().BeTrue();
        CustomAttributeExtensions.IsDefined(typeof(AttributePresenceLeaf), typeof(PlanMarkerAttribute), true).Should().BeFalse();
        Attribute.IsDefined(typeof(AttributePresenceLeaf), typeof(PlanMarkerAttribute)).Should().BeFalse();
    }

    private static void Compare(IGeneratedAttributeProvider generated, MemberInfo runtime)
    {
        foreach (bool inherit in new[] { false, true })
            generated.GetCustomAttributes<RepeatableMarkerAttribute>(inherit).Select(a => a.Value)
                .Should().Equal(runtime.GetCustomAttributes<RepeatableMarkerAttribute>(inherit).Select(a => a.Value));
    }
}
