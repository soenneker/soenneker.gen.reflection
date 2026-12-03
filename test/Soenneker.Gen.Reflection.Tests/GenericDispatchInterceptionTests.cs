using System;
using System.Linq.Expressions;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class GenericDispatchInterceptionTests
{
    [Test]
    public void Type_literals_use_direct_calls_and_unknown_models_keep_the_type_overload()
    {
        var factory = new DirectDispatchProbe();
        factory.Build(typeof(int)).Should().Be(0);
        For<Guid>(factory).Should().Be(Guid.Empty);
        Type selected = factory.RuntimeCalls == 0 ? typeof(int) : typeof(byte);
        factory.Build(selected).Should().Be(0);
        factory.RuntimeCalls.Should().Be(0);
        // A candidate inferred from the initializer can be replaced before the call.
        selected = RuntimeType();
        factory.Build(selected).Should().Be(TimeSpan.Zero);
        factory.RuntimeCalls.Should().Be(1);

        var open = typeof(GenericDispatchInterceptionTests).GetMethod(nameof(For))!;
        open.MakeGenericMethod(typeof(DateTime)).Invoke(null, [factory]).Should().Be(default(DateTime));
        factory.RuntimeCalls.Should().Be(2);

        Expression<Func<object>> expression = () => factory.Build(typeof(int));
        expression.Compile()().Should().Be(0);
        factory.RuntimeCalls.Should().Be(3);
    }

    private static Type RuntimeType() => Type.GetType("System.TimeSpan", throwOnError: true)!;

    public static object For<T>(DirectDispatchProbe factory) => factory.Build(typeof(T));
}
