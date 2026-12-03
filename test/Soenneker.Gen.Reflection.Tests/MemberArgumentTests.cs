using System;
using System.Collections.Generic;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class MemberArgumentTests
{
    [Test]
    public void Fields_and_properties_dispatch_their_declared_arguments_in_CLR_order()
    {
        var plan = GeneratedPlans.GetPlan<MemberArgumentModel>()!;
        var single = new TypeIdentityVisitor();
        var pair = new TypePairIdentityVisitor();
        var items = plan.GetMember(nameof(MemberArgumentModel.Items), MemberTypes.Property)!;
        items.GenericTypeDefinition.Should().Be(typeof(List<>));
        items.TryVisitGenericArguments(single, out var element).Should().BeTrue();
        element.Should().Be(typeof(int?));
        items.TryVisitGenericArguments(pair, out _).Should().BeFalse();

        var map = plan.GetMember(nameof(MemberArgumentModel.Map), MemberTypes.Field)!;
        map.GenericTypeDefinition.Should().Be(typeof(Dictionary<,>));
        map.TryVisitGenericArguments(pair, out var arguments).Should().BeTrue();
        arguments.Should().Be((typeof(Guid), typeof(string)));

        var nested = plan.GetMember(nameof(MemberArgumentModel.Nested), MemberTypes.Property)!;
        nested.GenericTypeDefinition.Should().Be(typeof(GenericBaseOuter<>.Inner<>));
        nested.TryVisitGenericArguments(pair, out arguments).Should().BeTrue();
        arguments.Should().Be((typeof(int), typeof(string)));

        var triple = plan.GetMember(nameof(MemberArgumentModel.Triple), MemberTypes.Property)!;
        triple.GenericTypeDefinition.Should().Be(typeof(Tuple<,,>));
        triple.TryVisitGenericArguments(pair, out _).Should().BeFalse();
        plan.GetMember(nameof(MemberArgumentModel.Count), MemberTypes.Property)!.GenericTypeDefinition.Should().BeNull();
    }
}
