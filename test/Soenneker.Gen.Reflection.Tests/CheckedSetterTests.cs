using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class CheckedSetterTests
{
    [Test]
    public void Array_members_describe_the_declared_shape_without_a_value_instance()
    {
        var plan = GeneratedPlans.GetPlan<CheckedSetterModel>()!;
        var matrix = (GeneratedArrayDataMember)plan.GetMember("Matrix", MemberTypes.Field)!;
        matrix.Rank.Should().Be(2);
        matrix.IsSZArray.Should().BeFalse();
        matrix.ElementType.Should().Be(typeof(int[]));
        matrix.InnermostElementType.Should().Be(typeof(int));
        matrix.InnermostElementTraits.HasFlag(GeneratedTypeTraits.Primitive).Should().BeTrue();
        var rows = (GeneratedArrayDataMember)plan.GetMember("Rows", MemberTypes.Property)!;
        rows.Rank.Should().Be(1);
        rows.IsSZArray.Should().BeTrue();
        rows.ElementType.Should().Be(typeof(string[]));
        rows.InnermostElementType.Should().Be(typeof(string));
    }

    [Test]
    public void Checks_before_mutation_and_preserves_boxed_struct_and_nullable_semantics()
    {
        var plan = GeneratedPlans.GetPlan<CheckedSetterModel>()!;
        object model = new CheckedSetterModel();
        var count = plan.GetMember("Count", MemberTypes.Property)!.CheckedSetter!;
        count(model, 4).Should().BeTrue();
        count(model, 5L).Should().BeFalse();
        ((CheckedSetterModel)model).Count.Should().Be(4);
        count(model, null).Should().BeTrue();
        ((CheckedSetterModel)model).Count.Should().BeNull();
        var name = plan.GetMember("Name", MemberTypes.Property)!;
        name.CheckedSetter!(model, "ok").Should().BeTrue();
        name.CheckedSetter(model, new object()).Should().BeFalse();
        ((CheckedSetterModel)model).Name.Should().Be("ok");
        name.CheckedSetter(model, null).Should().BeTrue();
        plan.GetMember("ReadOnly", MemberTypes.Property)!.CheckedSetter.Should().BeNull();
        foreach (var member in plan.Members)
        {
            var legacy = new GeneratedDataMember(member.Name, member.ValueType, member.Kind, false, null, null);
            member.ValueTypeTraits.Should().Be(legacy.ValueTypeTraits);
        }
        plan.GetMember("Callback", MemberTypes.Field)!.ValueTypeTraits.HasFlag(GeneratedTypeTraits.Delegate).Should().BeTrue();
    }
}
