using System;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class MemberEnumerationTests
{
    private int Hidden => 17;

    [Test]
    public void Count_call_discovers_model_without_explicit_registration()
    {
        Type type = SelectModel();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
        GeneratedReflection.TryGetMemberCount(type, MemberTypes.Property, flags, out int count).Should().BeTrue();
        count.Should().Be(1);
        GeneratedReflection.TryGetMemberCount(new TypeDelegator(type), MemberTypes.Property, flags, out _).Should().BeFalse();
    }

    private static Type SelectModel() => typeof(InferredCountModel);

    [Test]
    public void Generated_counts_match_CLR_for_dynamic_public_selections()
    {
        var type = typeof(PropertyAccessProbe);
        var plan = GeneratedReflection.GetPlan<PropertyAccessProbe>()!;
        foreach (var scope in new[] { BindingFlags.Instance, BindingFlags.Static, BindingFlags.Instance | BindingFlags.Static, (BindingFlags)0 })
        {
            var flags = BindingFlags.Public | BindingFlags.DeclaredOnly | scope;
            foreach (var kind in new[] { MemberTypes.Constructor, MemberTypes.Field, MemberTypes.Event, MemberTypes.Property, MemberTypes.Method })
            {
                plan.TryGetMemberCount(kind, flags, out int count).Should().BeTrue();
                count.Should().Be(type.GetMembers(flags).Count(member => member.MemberType == kind));
            }
        }

        GeneratedReflection.TryGetMemberCount(type, MemberTypes.Property, BindingFlags.Public | BindingFlags.Instance, out int properties).Should().BeTrue();
        properties.Should().Be(4);
        plan.TryGetMemberCount(MemberTypes.Method, BindingFlags.Public | BindingFlags.Instance, out int unknown).Should().BeFalse();
        unknown.Should().Be(0);
        plan.TryGetMemberCount(MemberTypes.Field, BindingFlags.NonPublic | BindingFlags.Instance, out _).Should().BeFalse();
        var privatePlan = GeneratedReflection.GetPlan<MemberEnumerationTests>()!;
        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        privatePlan.TryGetMemberCount(MemberTypes.Property, hidden, out var privateCount).Should().BeTrue();
        privateCount.Should().Be(1);
    }

    [Test]
    public void Counts_public_declarations_and_preserves_observable_contents()
    {
        const BindingFlags declared = BindingFlags.Public | BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static;
        typeof(PropertyAccessProbe).GetConstructors().Length.Should().Be(1);
        typeof(PropertyAccessProbe).GetProperties().Length.Should().Be(5);
        typeof(PropertyAccessProbe).GetProperties(BindingFlags.Instance | BindingFlags.Public).LongLength.Should().Be(4);
        typeof(PropertyAccessProbe).GetMethods(declared).Length.Should().Be(10);
        typeof(PropertyAccessProbe).GetEvents().Any().Should().BeFalse();
        typeof(PropertyAccessProbe).GetProperties().Count().Should().Be(5);
        typeof(PropertyAccessProbe).GetProperties().Any(p => p.Name == "Number").Should().BeTrue();
        typeof(PropertyAccessProbe).GetFields().Should().BeEmpty();
        typeof(PropertyAccessProbe).GetProperties()[0].Name.Should().NotBeNullOrEmpty();

        Type model = typeof(PropertyAccessProbe);
        model = new TypeDelegator(typeof(string));
        model.GetProperties().Length.Should().Be(typeof(string).GetProperties().Length);
    }
}
