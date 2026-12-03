using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class GenericTypeInterceptionTests
{
    [Test]
    public void Runtime_definition_and_arguments_preserve_type_identity_and_virtual_dispatch()
    {
        Type definition = typeof(Dictionary<,>);
        Type[] arguments = { typeof(string), typeof(int) };
        definition.MakeGenericType(arguments).Should().BeSameAs(typeof(Dictionary<string, int>));
        definition = typeof(Dictionary<,>.KeyCollection);
        definition.MakeGenericType(arguments).Should().BeSameAs(typeof(Dictionary<string, int>.KeyCollection));
        Type custom = new DelegatingGenericType(typeof(List<>));
        custom.MakeGenericType(arguments).Should().Be(typeof(Guid));
        Expression<Func<Type>> expression = () => typeof(List<>).MakeGenericType(typeof(int));
        ((MethodCallExpression)expression.Body).Method.DeclaringType.Should().Be(typeof(Type));
    }

    [Test]
    public void Misses_invalid_arguments_and_null_receivers_follow_the_original_overload()
    {
        var definition = typeof(Nullable<>);
        Func<Type[], Type> original = definition.MakeGenericType;
        foreach (Type[] arguments in new[] { Type.EmptyTypes, new[] { typeof(string) }, new Type[] { null! }, null! })
        {
            var expected = Capture(() => original(arguments));
            var actual = Capture(() => definition.MakeGenericType(arguments));
            actual.GetType().Should().Be(expected.GetType());
            (actual as ArgumentException)?.ParamName.Should().Be((expected as ArgumentException)?.ParamName);
        }
        // This combination is constructed solely from runtime arguments.
        Type valueType = Type.GetType("System.UInt16", true)!;
        definition.MakeGenericType(valueType).Should().BeSameAs(original(new[] { valueType }));
        Type? absent = null;
        (absent?.MakeGenericType(typeof(int))).Should().BeNull();
        Action nullReceiver = () => absent!.MakeGenericType(typeof(int));
        nullReceiver.Should().ThrowExactly<NullReferenceException>();
    }

    [Test]
    public void Literal_arguments_register_valid_constrained_types()
    {
        var result = typeof(Nullable<>).MakeGenericType(typeof(TimeOnly));
        GeneratedReflection.GetClosedType(typeof(Nullable<>), typeof(TimeOnly)).Should().BeSameAs(result);
        Action invalid = () => typeof(Nullable<>).MakeGenericType(typeof(string));
        invalid.Should().ThrowExactly<ArgumentException>();
    }

    private static Exception Capture(Func<Type> action)
    {
        try { action(); }
        catch (Exception e) { return e; }
        throw new InvalidOperationException("Expected generic construction to fail.");
    }
}
