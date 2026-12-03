using System;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class FieldSelectionTests
{
    [Test]
    public void Field_name_selection_matches_hiding_case_and_ambiguity()
    {
        var plan = GeneratedPlans.GetPlan<FieldSelectionModel>()!;
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase;
        plan.TryGetField("shadow", flags, out var found).Should().BeTrue();
        found!.DeclaringType.Should().Be(typeof(FieldSelectionModel).GetField("shadow", flags)!.DeclaringType);
        plan.TryGetField("missing", flags, out var missing).Should().BeTrue();
        missing.Should().BeNull();
        Action ambiguous = () => plan.TryGetField("case", flags, out _);
        ambiguous.Should().Throw<AmbiguousMatchException>();
    }

    [Test]
    public void Field_selections_match_reflection_for_every_mask()
    {
        var type = typeof(FieldSelectionModel);
        var instance = new FieldSelectionModel { Count = 9 };
        var plan = GeneratedPlans.GetPlan<FieldSelectionModel>()!;
        for (int mask = 0; mask <= 126; mask += 2)
        {
            var flags = (BindingFlags)mask | BindingFlags.IgnoreCase;
            plan.TryGetFields(flags, out var selected).Should().BeTrue(flags.ToString());
            var expected = type.GetFields(flags);
            foreach (var name in expected.Select(f => f.Name).Append("Missing").Distinct())
            {
                var exactFlags = flags & ~BindingFlags.IgnoreCase;
                plan.TryGetField(name, exactFlags, out var field).Should().BeTrue();
                plan.TryGetFieldType(name, exactFlags, out var valueType).Should().BeTrue();
                valueType.Should().Be(type.GetField(name, exactFlags)?.FieldType);
                (field?.DeclaringType).Should().Be(type.GetField(name, exactFlags)?.DeclaringType);
                (field == null).Should().Be(type.GetField(name, exactFlags) == null);
            }
            selected.Select(f => (f.DeclaringType, f.Name)).Should().Equal(expected.Select(f => (f.DeclaringType, f.Name)), flags.ToString());
            for (int i = 0; i < expected.Length; i++)
                selected[i].Getter!(instance).Should().Be(expected[i].GetValue(instance));
        }
        var constants = BindingFlags.Public | BindingFlags.Static;
        plan.TryGetFields(constants, out var first).Should().BeTrue();
        plan.TryGetFields(constants, out var second).Should().BeTrue();
        first.Should().BeSameAs(second);
    }

    [Test]
    public void Unavailable_external_private_fields_report_an_incomplete_selection()
    {
        var plan = GeneratedPlans.GetPlan<Version>()!;
        plan.TryGetFields(BindingFlags.DeclaredOnly | BindingFlags.NonPublic | BindingFlags.Instance, out var fields).Should().BeFalse();
        fields.Should().BeEmpty();
    }
}
