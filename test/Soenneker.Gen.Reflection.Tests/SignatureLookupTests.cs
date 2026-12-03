using System;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class SignatureLookupTests
{
    [Test]
    public void Individual_types_resolve_the_same_overloads_as_signature_arrays()
    {
        var text = GeneratedPlans.GetPlan<SignatureLookupModel>()!;
        var str = typeof(string);
        var number = typeof(int);
        var comparison = typeof(StringComparison);
        var one = text.GetMethod("IndexOf", str);
        one.Should().NotBeNull();
        one.Should().BeSameAs(text.GetMethod("IndexOf", new[] { str }));
        var two = text.GetMethod("IndexOf", str, comparison);
        two.Should().NotBeNull();
        two.Should().BeSameAs(text.GetMethod("IndexOf", new[] { str, comparison }));
        var three = text.GetMethod("IndexOf", str, number, number);
        three.Should().NotBeNull();
        three.Should().BeSameAs(text.GetMethod("IndexOf", new[] { str, number, number }));
        var four = text.GetMethod("IndexOf", str, number, number, comparison);
        four!.Invoke(new SignatureLookupModel("target"), "r", 0, 6, StringComparison.Ordinal).Should().Be(2);
        four.Should().BeSameAs(text.GetMethod("IndexOf", new[] { str, number, number, comparison }));
        text.GetMethod("IndexOf", str, str, number, comparison).Should().BeNull();

        var model = GeneratedPlans.GetPlan<PlanTestModel>()!;
        model.GetConstructor(number)!.Invoke(null, 5).Should().BeOfType<PlanTestModel>();
        model.GetMethod("Update", number.MakeByRefType(), str.MakeByRefType()).Should().NotBeNull();
        var index = GeneratedPlans.GetPlan<IndexerTestModel>()!;
        index.GetIndexer("Cell", number, number).Should().BeSameAs(index.GetIndexer("Cell", new[] { number, number }));
        index.GetIndexer("Cell", number, number, number).Should().BeNull();
    }
}
