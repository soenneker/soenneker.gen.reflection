using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class InterfaceQueryTests
{
    [Test]
    public void Conditional_receivers_preserve_null_and_virtual_dispatch_for_hits_and_misses()
    {
        Type?[] receivers = [typeof(GenericBaseLeaf), null, new DelegatingInterfaceType(), typeof(QueryContractModel)];
        string name = new string("IQueryContract`1".ToCharArray());
        foreach (var receiver in receivers)
        {
            var expected = receiver is null ? null : ((Func<string, Type?>)receiver.GetInterface)(name);
            var found = receiver?.GetInterface(name);
            found.Should().Be(expected);
            var miss = receiver?.GetInterface("MissingContract");
            miss.Should().Be(receiver is DelegatingInterfaceType ? typeof(string) : null);
        }
    }

    [Test]
    public void Runtime_names_on_observed_receivers_preserve_clr_lookup_and_overrides()
    {
        Type[] receivers = [typeof(QueryContractModel), typeof(AmbiguousQueryContract), new DelegatingInterfaceType()];
        foreach (var receiver in receivers)
        {
            Func<string, bool, Type?> clr = receiver.GetInterface;
            foreach (var name in new[] { "IQueryContract`1", "Soenneker.Gen.Reflection.Tests.IQueryContract`1", "missing", "iquerycontract`1" })
            foreach (var ignoreCase in new[] { false, true })
            {
                Type? expected;
                try { expected = clr(name, ignoreCase); }
                catch (AmbiguousMatchException)
                {
                    Action lookup = () => receiver.GetInterface(name, ignoreCase);
                    lookup.Should().ThrowExactly<AmbiguousMatchException>();
                    continue;
                }
                receiver.GetInterface(name, ignoreCase).Should().Be(expected);
            }
        }
    }

    [Test]
    public void Interface_arrays_preserve_contents_order_and_independent_mutation()
    {
        GeneratedPlans.GetPlan<AmbiguousQueryContract>()!.InterfaceCount.Should().Be(2);
        GeneratedPlans.GetPlan<PartialBaseCandidate>()!.InterfaceCount.Should().BeNull();
        Type[] types = [typeof(QueryContractModel), typeof(AmbiguousQueryContract), typeof(PartialBaseCandidate), new DelegatingInterfaceType()];
        foreach (var type in types)
        {
            Func<Type[]> original = type.GetInterfaces;
            var expected = original();
            var actual = type.GetInterfaces();
            actual.Should().Equal(expected);
            type.GetInterfaces().Length.Should().Be(expected.Length);
            type.GetInterfaces().LongLength.Should().Be(expected.LongLength);
            if (actual.Length > 0)
            {
                actual[0] = typeof(void);
                type.GetInterfaces().Should().Equal(expected);
            }
        }
        typeof(AmbiguousQueryContract).GetInterfaces().Length.Should().Be(2);
        typeof(GenericBaseLeaf).GetInterfaces().Should().BeEmpty();
    }

    [Test]
    public void Runtime_types_preserve_conditional_access_and_virtual_dispatch()
    {
        static Type? Find(Type? type, bool ignoreCase) => type?.GetInterface("IQueryContract`1", ignoreCase);
        Find(typeof(QueryContractModel), false).Should().Be(typeof(IQueryContract<int>));
        Find(null, false).Should().BeNull();
        Find(typeof(string), true).Should().BeNull();
        Find(new DelegatingInterfaceType(), false).Should().Be(typeof(string));
        Action ambiguous = () => Find(typeof(AmbiguousQueryContract), false);
        ambiguous.Should().ThrowExactly<AmbiguousMatchException>();
    }

    [Test]
    public void Names_and_exceptions_match_runtime_interface_binding()
    {
        var expectedType = typeof(IQueryContract<int>);
        typeof(QueryContractModel).GetInterface("IQueryContract`1").Should().Be(expectedType);
        typeof(QueryContractModel).GetInterface("Soenneker.Gen.Reflection.Tests.IQueryContract`1").Should().Be(expectedType);
        typeof(QueryContractModel).GetInterface("Missing").Should().BeNull();
        foreach (bool ignoreCase in new[] { false, true })
        {
            typeof(QueryContractModel).GetInterface("iquerycontract`1", ignoreCase).Should().Be(ignoreCase ? expectedType : null);
            foreach (string name in new[] { "IQueryContract`1", "iquerycontract`1", "Wrong.IQueryContract`1", ".IQueryContract`1", "Missing" })
            {
                Func<string, bool, Type?> original = typeof(QueryContractModel).GetInterface;
                typeof(QueryContractModel).GetInterface(name, ignoreCase).Should().Be(original(name, ignoreCase));
            }
        }
        Action ambiguous = () => typeof(AmbiguousQueryContract).GetInterface("IQueryContract`1");
        ambiguous.Should().ThrowExactly<AmbiguousMatchException>();
        Action invalid = () => typeof(QueryContractModel).GetInterface(null!);
        invalid.Should().ThrowExactly<ArgumentNullException>();
    }
}
