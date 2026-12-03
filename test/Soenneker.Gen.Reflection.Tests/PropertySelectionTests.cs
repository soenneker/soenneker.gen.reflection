using System;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class PropertySelectionTests
{
    [Test]
    public void Named_lookups_can_succeed_when_an_unrelated_member_cannot_be_represented()
    {
        var plan = GeneratedPlans.GetPlan<NamedLookupModel>()!;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
        plan.TryGetProperties(flags, out _).Should().BeFalse();
        plan.TryGetProperty("Value", flags, out var property).Should().BeTrue();
        property!.Value.Member!.Getter!(new NamedLookupModel()).Should().Be(5);
        plan.TryGetProperty("Other", flags, out var other).Should().BeTrue();
        other.Should().BeNull();
        plan.TryGetProperty("Span", flags, out _).Should().BeFalse();
        plan.TryGetPropertyType("Span", flags, out var span).Should().BeTrue();
        span.Should().Be(typeof(ReadOnlySpan<int>));
        plan.TryGetProperty("Value", BindingFlags.Public | BindingFlags.Static, out property).Should().BeTrue();
        property.Should().BeNull();
    }

    [Test]
    public void All_masks_match_reflection_on_a_closed_generic_hierarchy()
    {
        foreach (var plan in new[] { GeneratedPlans.GetPlan<PropertySelectionModel>()!, GeneratedPlans.GetPlan<PropertySelectionLeaf>()! })
        {
            for (int mask = 0; mask <= 126; mask += 2)
            {
                var flags = (BindingFlags)mask;
                plan.TryGetProperties(flags, out var actual).Should().BeTrue(flags.ToString());
                var expected = plan.Type.GetProperties(flags);
                actual.Select(p => (p.DeclaringType, p.Name, p.ValueType, string.Join(",", p.ParameterTypes.Select(t => t.Name))))
                    .Should().Equal(expected.Select(p => (p.DeclaringType, p.Name, p.PropertyType,
                        string.Join(",", p.GetIndexParameters().Select(i => i.ParameterType.Name)))), flags.ToString());
            }
        }
    }

    [Test]
    public void Property_lookup_checks_signature_and_ambiguity()
    {
        var plan = GeneratedPlans.GetPlan<PropertySelectionModel>()!;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
        plan.TryGetProperty("Item", flags, typeof(int), new[] { typeof(int) }, out var item).Should().BeTrue();
        item!.Value.Indexer!.Getter!.Invoke(new PropertySelectionModel(), 9).Should().Be(9);
        plan.TryGetProperty("Value", flags, typeof(string), null, out var typed).Should().BeTrue();
        typed!.Value.DeclaringType.Should().Be(typeof(PropertySelectionModel).GetProperty("Value", typeof(string))!.DeclaringType);
        Action ambiguous = () => plan.TryGetProperty("Description", flags, out _);
        ambiguous.Should().Throw<AmbiguousMatchException>();
        Action ignoreCase = () => plan.TryGetProperty("case", flags | BindingFlags.IgnoreCase, out _);
        ignoreCase.Should().Throw<AmbiguousMatchException>();
        plan.TryGetProperty("Hidden", flags, out var hidden).Should().BeTrue();
        hidden.Should().BeNull();
        var leaf = GeneratedPlans.GetPlan<PropertySelectionLeaf>()!;
        leaf.TryGetProperty("Hidden", flags, out hidden).Should().BeTrue();
        hidden!.Value.Member!.Getter!(new PropertySelectionLeaf()).Should().Be(1);
    }
}
