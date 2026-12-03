using System;
using System.Collections.Generic;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class TypeTraitsTests
{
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
