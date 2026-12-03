using System;
using System.Collections.Generic;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class HelperTypeFlowTests
{
    [Test]
    public void Generic_bridges_receive_closed_types_from_helper_return_values()
    {
        var host = new GenericLookupModel();
        foreach (bool first in new[] { true, false })
        {
            var selected = TypeFlowHelper<decimal>.Select<Guid>(first, typeof(KeyValuePair<byte, TimeSpan>));
            host.Identify(selected).Should().Be(selected);
        }
        var recursive = TypeFlowHelper<string>.Recursive<DateTimeOffset>(2);
        host.Identify(recursive).Should().Be(recursive);
    }

    [Test]
    public void Reflection_queries_keep_virtual_dispatch_for_unanticipated_helper_results()
    {
        Type unknown = new TypeDelegator(typeof(IComparable<long>));
        static Type Pick(bool first, Type fallback) => first ? typeof(List<int>) : fallback;
        foreach (bool first in new[] { true, false })
        {
            var selected = Pick(first, unknown);
            if (first)
                selected.GetGenericArguments().Should().Equal(typeof(int));
            else
            {
                Action read = () => selected.GetGenericArguments();
                read.Should().ThrowExactly<NotSupportedException>();
            }
        }
    }
}
