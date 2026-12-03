using System;
using System.Linq.Expressions;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class ActivationTests
{
    [Test]
    public void Inferred_elements_and_runtime_dimensions_match_the_original_array_factory()
    {
        Func<Type, int[], int[], Array> original = Array.CreateInstance;
        foreach (Type element in new[] { typeof(string), typeof(int[,]) })
        {
            Array.CreateInstance(element, 4).GetType().Should().Be(element.MakeArrayType());
            foreach (int[] lengths in new int[][] { [2], [2, 0], [1, 2, 1], [1, 1, 1, 2], [1, 1, 1, 1, 1] })
            {
                var bounds = new int[lengths.Length];
                foreach (var lower in new[] { 0, -1 })
                {
                    bounds[0] = lower;
                    Array result = Array.CreateInstance(element, lengths, bounds);
                    var expected = original(element, lengths, bounds);
                    result.GetType().Should().Be(expected.GetType());
                    result.GetLowerBound(0).Should().Be(expected.GetLowerBound(0));
                    result.Length.Should().Be(expected.Length);
                }
                Array.CreateInstance(element, lengths).GetType().Should().Be(original(element, lengths, new int[lengths.Length]).GetType());
            }
            Array.CreateInstance(element, new long[] { 0, 1 }).GetType().Should().Be(element.MakeArrayType(2));
            Array.CreateInstance(element, 1, 1, 1, 1).Rank.Should().Be(4);
        }
        Func<Type, long[], Array> longFactory = Array.CreateInstance;
        long[] overflow = [(long)int.MaxValue + 1];
        Action expectedFailure = () => longFactory(typeof(byte), overflow);
        Action actualFailure = () => Array.CreateInstance(typeof(byte), overflow);
        actualFailure.Should().Throw<Exception>().Which.GetType().Should().Be(expectedFailure.Should().Throw<Exception>().Which.GetType());
    }

    [Test]
    public void Intercepted_arrays_preserve_element_type_dimensions_and_invalid_length_errors()
    {
        var vector = Array.CreateInstance(typeof(int[,]), 5);
        vector.GetType().Should().Be(typeof(int[,]).MakeArrayType());
        vector.Length.Should().Be(5);
        var matrix = Array.CreateInstance(typeof(string), 2, 3);
        matrix.GetType().Should().Be(typeof(string[,]));
        matrix.GetLength(1).Should().Be(3);
        Array.CreateInstance(length3: 4, elementType: typeof(decimal), length1: 1, length2: 2)
            .GetType().Should().Be(typeof(decimal[,,]));
        Action bad = () => Array.CreateInstance(typeof(string), 1, -1);
        bad.Should().ThrowExactly<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("length2");
    }

    [Test]
    public void Runtime_plans_distinguish_nullable_success_from_unavailable_construction()
    {
        GeneratedReflection.TryCreateInstance(typeof(int?), out var value).Should().BeTrue();
        value.Should().BeNull();
        GeneratedReflection.TryCreateInstance(typeof(ExplicitDefaultModel), out value).Should().BeTrue();
        ((ExplicitDefaultModel)value!).Number.Should().Be(42);
        GeneratedReflection.TryCreateInstance(typeof(ParameterModel), out value).Should().BeFalse();
        value.Should().BeNull();
        Action throws = () => GeneratedReflection.TryCreateInstance(typeof(ThrowingActivationModel), out _);
        throws.Should().ThrowExactly<FormatException>();
    }

    [Test]
    public void Intercepted_activator_preserves_constructor_exceptions_and_expression_tree_identity()
    {
        var model = Activator.CreateInstance<ExplicitDefaultModel>();
        model.Number.Should().Be(42);
        Activator.CreateInstance(typeof(int?)).Should().BeNull();
        Type runtimeType = model.GetType();
        ((ExplicitDefaultModel)Activator.CreateInstance(runtimeType)!).Number.Should().Be(42);
        Action throws = () => Activator.CreateInstance(typeof(ThrowingActivationModel));
        throws.Should().ThrowExactly<TargetInvocationException>().WithInnerExceptionExactly<FormatException>();
        Expression<Func<ExplicitDefaultModel>> expression = () => Activator.CreateInstance<ExplicitDefaultModel>();
        ((MethodCallExpression)expression.Body).Method.DeclaringType.Should().Be(typeof(Activator));
        runtimeType = typeof(ParameterModel);
        Action missing = () => Activator.CreateInstance(runtimeType);
        missing.Should().ThrowExactly<MissingMethodException>();
    }
}
