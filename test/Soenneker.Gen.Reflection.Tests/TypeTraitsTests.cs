using System;
using System.Collections.Generic;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class TypeTraitsTests
{
    [Test]
    public void Stateful_visitor_preserves_the_closed_type_and_each_calls_state()
    {
        var visitor = new TypeIdentityVisitor();
        var plan = GeneratedPlans.GetPlan<int?>()!;
        plan.TryVisit(visitor, 7, out var first).Should().BeTrue();
        first.Should().Be((typeof(int?), 7));
        plan.TryVisit(visitor, -2, out var second).Should().BeTrue();
        second.Should().Be((typeof(int?), -2));
        GeneratedPlans.GetPlan(typeof(Math))!.TryVisit(visitor, 4, out var unavailable).Should().BeFalse();
        unavailable.Should().Be(default((Type, int)));
    }

    [Test]
    public void Generic_interface_queries_distinguish_confirmed_absence_from_incomplete_metadata()
    {
        var empty = GeneratedPlans.GetPlan<GenericBaseLeaf>()!;
        empty.ImplementsGenericInterface().Should().BeFalse();
        empty.ImplementsGenericInterface(typeof(IEnumerable<>)).Should().BeFalse();
        var vector = GeneratedPlans.GetPlan<int[]>()!;
        vector.ImplementsGenericInterface().Should().BeTrue();
        vector.ImplementsGenericInterface(typeof(IList<>)).Should().BeTrue();
        var dictionary = GeneratedPlans.GetPlan<Dictionary<int, string>>()!;
        dictionary.ImplementsGenericInterface(typeof(IEnumerable<>)).Should().BeTrue();
        dictionary.ImplementsGenericInterface(typeof(IDictionary<,>)).Should().BeTrue();
        GeneratedPlans.GetPlan<PartialBaseCandidate>()!.ImplementsGenericInterface().Should().BeNull();
    }

    [Test]
    public void Element_visitor_receives_the_immediate_element_regardless_of_rank()
    {
        var visitor = new TypeIdentityVisitor();
        GeneratedPlans.GetPlan<string[,]>()!.TryVisitElementType(visitor, out var rectangular).Should().BeTrue();
        rectangular.Should().Be(typeof(string));
        GeneratedPlans.GetPlan<int[][]>()!.TryVisitElementType(visitor, out var jagged).Should().BeTrue();
        jagged.Should().Be(typeof(int[]));
        GeneratedPlans.GetPlan<int>()!.TryVisitElementType(visitor, out var missing).Should().BeFalse();
        missing.Should().BeNull();
    }

    [Test]
    public void Generic_argument_visitors_match_the_open_definition_and_preserve_argument_order()
    {
        var single = new TypeIdentityVisitor();
        var pair = new TypePairIdentityVisitor();
        var list = GeneratedPlans.GetPlan<List<string>>()!;
        list.TryVisitGenericArguments(typeof(List<>), single, out var element).Should().BeTrue();
        element.Should().Be(typeof(string));
        list.TryVisitGenericArguments(typeof(IList<>), single, out var missing).Should().BeFalse();
        missing.Should().BeNull();
        list.TryVisitGenericArguments(typeof(List<>), pair, out _).Should().BeFalse();
        var nested = GeneratedPlans.GetPlan<GenericBaseOuter<string>.Inner<int>>()!;
        nested.TryVisitGenericArguments(typeof(GenericBaseOuter<>.Inner<>), pair, out var args).Should().BeTrue();
        args.Should().Be((typeof(string), typeof(int)));
        nested.TryVisitGenericArguments(typeof(Dictionary<,>), pair, out _).Should().BeFalse();
    }

    [Test]
    public void Visitor_receives_the_exact_closed_type()
    {
        var visitor = new TypeIdentityVisitor();
        foreach (var plan in new[] { GeneratedPlans.GetPlan<int?>(), GeneratedPlans.GetPlan<string[,]>(), GeneratedPlans.GetPlan<IComparable<int>>() })
        {
            plan!.TryVisit(visitor, out var actual).Should().BeTrue();
            actual.Should().Be(plan.Type);
        }
        GeneratedPlans.GetPlan(typeof(Math))!.TryVisit(visitor, out var unavailable).Should().BeFalse();
        unavailable.Should().BeNull();
    }

    [Test]
    public void Generic_base_arguments_include_enclosing_arguments_in_runtime_order()
    {
        var plan = GeneratedPlans.GetPlan<GenericBaseLeaf>()!;
        plan.TryFindGenericBaseByNamePrefix("inner", StringComparison.OrdinalIgnoreCase, out var named).Should().BeTrue();
        named.Should().Be(typeof(GenericBaseOuter<string>.Inner<int>));
        plan.TryFindGenericBaseByNamePrefix("inner", StringComparison.Ordinal, out named).Should().BeTrue();
        named.Should().BeNull();
        GeneratedPlans.GetPlan<PartialBaseCandidate>()!.TryFindGenericBaseByNamePrefix("", StringComparison.Ordinal, out _).Should().BeFalse();
        plan.TryFindGenericBase(typeof(GenericBaseOuter<>.Inner<>), out var closed).Should().BeTrue();
        closed.Should().Be(typeof(GenericBaseOuter<string>.Inner<int>));
        plan.TryFindGenericBase(typeof(List<>), out var absent).Should().BeTrue();
        absent.Should().BeNull();
        GeneratedPlans.GetPlan<PartialBaseCandidate>()!.TryFindGenericBase(typeof(List<>), out _).Should().BeFalse();
        GeneratedPlans.GetPlan<List<int>>()!.TryFindGenericBase(typeof(List<>), out var self).Should().BeTrue();
        self.Should().Be(typeof(List<int>));
        plan.TryGetGenericBaseArgument(typeof(GenericBaseOuter<>.Inner<>), 0, out var outer).Should().BeTrue();
        outer.Should().Be(typeof(string));
        plan.TryGetGenericBaseArgument(typeof(GenericBaseOuter<>.Inner<>), 1, out var inner).Should().BeTrue();
        inner.Should().Be(typeof(int));
        plan.TryGetGenericBaseArgument(typeof(GenericBaseOuter<>.Inner<>), 2, out var missing).Should().BeFalse();
        missing.Should().BeNull();
        plan.TryGetGenericBaseArgument(typeof(List<>), 0, out _).Should().BeFalse();
        GeneratedPlans.GetPlan<Dictionary<string, int>>()!.TryGetGenericBaseArgument(typeof(Dictionary<,>), 1, out var value).Should().BeTrue();
        value.Should().Be(typeof(int));
    }

    [Test]
    public void Closed_type_categories_and_codes_match_the_runtime()
    {
        var plans = new[]
        {
            GeneratedPlans.GetPlan<int>(), GeneratedPlans.GetPlan<IntPtr>(), GeneratedPlans.GetPlan<decimal>(),
            GeneratedPlans.GetPlan<AliasFlags>(), GeneratedPlans.GetPlan<int?>(), GeneratedPlans.GetPlan<string[]>(),
            GeneratedPlans.GetPlan<DBNull>(), GeneratedPlans.GetPlan<Func<int>>(), GeneratedPlans.GetPlan<IComparable<int>>(),
            GeneratedPlans.GetPlan<Dictionary<string, int>>(), GeneratedPlans.GetPlan(typeof(Math))
        };
        foreach (var plan in plans)
        {
            var type = plan!.Type;
            plan.BaseType.Should().Be(type.BaseType);
            plan.Shape!.BaseType.Should().Be(type.BaseType);
            var traits = plan.Traits;
            traits.HasFlag(GeneratedTypeTraits.Class).Should().Be(type.IsClass, type.ToString());
            traits.HasFlag(GeneratedTypeTraits.Interface).Should().Be(type.IsInterface, type.ToString());
            traits.HasFlag(GeneratedTypeTraits.ValueType).Should().Be(type.IsValueType, type.ToString());
            traits.HasFlag(GeneratedTypeTraits.Enum).Should().Be(type.IsEnum, type.ToString());
            traits.HasFlag(GeneratedTypeTraits.Abstract).Should().Be(type.IsAbstract, type.ToString());
            traits.HasFlag(GeneratedTypeTraits.Sealed).Should().Be(type.IsSealed, type.ToString());
            traits.HasFlag(GeneratedTypeTraits.Primitive).Should().Be(type.IsPrimitive, type.ToString());
            traits.HasFlag(GeneratedTypeTraits.Array).Should().Be(type.IsArray, type.ToString());
            traits.HasFlag(GeneratedTypeTraits.ConstructedGenericType).Should().Be(type.IsConstructedGenericType, type.ToString());
            plan.TypeCode.Should().Be(Type.GetTypeCode(type), type.ToString());
        }
    }
}
