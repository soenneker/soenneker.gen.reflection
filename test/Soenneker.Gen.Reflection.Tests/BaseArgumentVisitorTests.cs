using System;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class BaseArgumentVisitorTests : IGeneratedGenericTypeVisitor<(Type, Type, Type?)>
{
    (Type, Type, Type?) IGeneratedGenericTypeVisitor<(Type, Type, Type?)>.Visit<T>(Type definition) =>
        (definition, typeof(T), null);

    (Type, Type, Type?) IGeneratedGenericTypeVisitor<(Type, Type, Type?)>.Visit<T, U>(Type definition) =>
        (definition, typeof(T), typeof(U));

    [Test]
    public void Visits_enclosing_and_immediate_base_arguments_in_CLR_order()
    {
        var plan = GeneratedReflection.GetPlan<GenericBaseLeaf>()!;
        plan.TryVisitBaseArguments(true, this, out var actual).Should().BeTrue();
        actual.Should().Be((typeof(GenericBaseOuter<>.Inner<>), typeof(string), typeof(int)));
    }
}
