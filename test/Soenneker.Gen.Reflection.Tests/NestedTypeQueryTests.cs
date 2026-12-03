using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class NestedTypeQueryTests
{
    [Test]
    public void Nested_metadata_uses_open_definitions_CLR_order_and_fresh_arrays()
    {
        typeof(Environment).GetNestedType("SpecialFolder").Should().Be(typeof(Environment.SpecialFolder));
        typeof(System.Collections.Generic.List<int>).GetNestedType("Enumerator").Should().Be(typeof(System.Collections.Generic.List<>.Enumerator));
        Type closed = typeof(NestedQueryModel<int>);
        Func<Type[]> clr = closed.GetNestedTypes;
        var plan = GeneratedReflection.GetPlan<NestedQueryModel<int>>()!;
        plan.PublicNestedTypes.Should().Equal(clr());
        plan.GetDeclaredNestedType("Hidden").Should().BeNull();
        plan.GetDeclaredNestedType("Hidden", true).Should().Be(typeof(NestedQueryModel<>.Hidden));
        plan.GetDeclaredNestedType("Private", true).Should().BeNull();
        plan.GetDeclaredNestedType("Alpha`1").Should().Be(typeof(NestedQueryModel<>.Alpha<>));
        var first = closed.GetNestedTypes();
        first.Should().Equal(clr());
        first[0] = typeof(int);
        closed.GetNestedTypes().Should().Equal(clr());
        typeof(NestedQueryModel<>).GetNestedType("Alpha`1").Should().Be(typeof(NestedQueryModel<>.Alpha<>));
        typeof(NestedQueryModel<int>).GetNestedType("Hidden", BindingFlags.NonPublic).Should().Be(typeof(NestedQueryModel<>.Hidden));
        closed.GetNestedType("Private", BindingFlags.NonPublic).Should().NotBeNull();
        closed.GetNestedType("Zebra").Should().Be(typeof(NestedQueryModel<>.Zebra));
    }

    [Test]
    public void Variable_names_receivers_and_flags_keep_CLR_lookup_behavior()
    {
        static Type? Lookup(Type unknown, string name, bool known)
        {
            var owner = known ? typeof(NestedQueryModel<long>) : unknown;
            return owner.GetNestedType(name);
        }

        Lookup(typeof(Environment), "Alpha`1", true).Should().Be(typeof(NestedQueryModel<>.Alpha<>));
        Lookup(typeof(Environment), "SpecialFolder", false).Should().Be(typeof(Environment.SpecialFolder));
        Lookup(typeof(Environment), "Missing", true).Should().BeNull();
        Action invalid = () => Lookup(typeof(Environment), null!, true);
        invalid.Should().ThrowExactly<ArgumentNullException>();
        BindingFlags flags = BindingFlags.Public | BindingFlags.IgnoreCase;
        typeof(NestedQueryModel<int>).GetNestedType("zebra", flags).Should().Be(typeof(NestedQueryModel<>.Zebra));
        new TypeDelegator(typeof(Environment)).GetNestedType("SpecialFolder").Should().Be(typeof(Environment.SpecialFolder));
    }
}
