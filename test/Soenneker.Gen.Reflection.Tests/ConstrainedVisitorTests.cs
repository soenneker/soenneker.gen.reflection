using System;
using AwesomeAssertions;
using Soenneker.Gen.Reflection;

namespace Soenneker.Gen.Reflection.Tests;

public class ConstrainedVisitorTests : IGeneratedEnumVisitor<Type>, IGeneratedStructVisitor<Type>
{
    Type IGeneratedEnumVisitor<Type>.Visit<T>() => typeof(T);
    Type IGeneratedStructVisitor<Type>.Visit<T>() => typeof(T);

    [Test]
    public void Mixed_rank_arrays_report_the_underlying_leaf_without_unwrapping_nullable_types()
    {
        var plan = GeneratedReflection.GetPlan<int?[][,]>()!;
        plan.TryGetInnermostArrayElement(out var element, out var traits).Should().BeTrue();
        element.Should().Be(typeof(int?));
        traits.HasFlag(GeneratedTypeTraits.ValueType).Should().BeTrue();
        GeneratedReflection.GetPlan<DayOfWeek>()!.TryGetInnermostArrayElement(out _, out _).Should().BeFalse();
    }

    [Test]
    public void Visitors_receive_the_closed_type_satisfying_their_constraint()
    {
        var enumPlan = GeneratedReflection.GetPlan<DayOfWeek>()!;
        enumPlan.TryVisitEnum(this, out var type).Should().BeTrue();
        type.Should().Be(typeof(DayOfWeek));
        enumPlan.TryVisitNullableUnderlyingType(this, out _).Should().BeFalse();

        var nullablePlan = GeneratedReflection.GetPlan<DayOfWeek?>()!;
        nullablePlan.TryVisitNullableUnderlyingType(this, out var underlying).Should().BeTrue();
        underlying.Should().Be(typeof(DayOfWeek));
        nullablePlan.TryVisitEnum(this, out _).Should().BeFalse();
    }
}
