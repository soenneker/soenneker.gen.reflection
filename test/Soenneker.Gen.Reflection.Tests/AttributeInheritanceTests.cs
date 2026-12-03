using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class AttributeInheritanceTests
{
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

    private static void Compare(IGeneratedAttributeProvider generated, MemberInfo runtime)
    {
        foreach (bool inherit in new[] { false, true })
            generated.GetCustomAttributes<RepeatableMarkerAttribute>(inherit).Select(a => a.Value)
                .Should().Equal(runtime.GetCustomAttributes<RepeatableMarkerAttribute>(inherit).Select(a => a.Value));
    }
}
