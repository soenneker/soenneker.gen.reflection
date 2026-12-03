using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class TypeRelationshipTests
{
    [Test]
    public void Relationships_match_CLR_inheritance_variance_nullable_and_numeric_rules()
    {
        typeof(GenericBaseLeaf).IsSubclassOf(typeof(GenericBaseOuter<string>.Inner<int>)).Should().BeTrue();
        typeof(GenericBaseLeaf).IsSubclassOf(typeof(GenericBaseLeaf)).Should().BeFalse();
        typeof(GenericBaseLeaf).IsAssignableTo(typeof(TypeRelationshipTests)).Should().BeFalse();
        typeof(IEnumerable<object>).IsAssignableFrom(typeof(List<string>)).Should().BeTrue();
        typeof(IList<object>).IsAssignableFrom(typeof(List<string>)).Should().BeFalse();
        typeof(int?).IsAssignableFrom(typeof(int)).Should().BeTrue();
        typeof(int).IsAssignableFrom(typeof(int?)).Should().BeFalse();
        typeof(int).IsAssignableTo(typeof(long)).Should().BeFalse();
        typeof(IDisposable).IsSubclassOf(typeof(object)).Should().BeTrue();
        typeof(string[]).IsAssignableTo(typeof(IEnumerable<object>)).Should().BeTrue();
        typeof(GenericBaseLeaf).IsSubclassOf(typeof(IDisposable)).Should().BeFalse();
        typeof(int[]).IsAssignableTo(typeof(uint[])).Should().BeTrue();
        Expression<Func<bool>> expression = () => typeof(List<int>).IsAssignableTo(typeof(IEnumerable<int>));
        ((MethodCallExpression)expression.Body).Method.Name.Should().Be("IsAssignableTo");
    }

    [Test]
    public void Inferred_pairs_preserve_CLR_results_for_each_combination()
    {
        foreach (Type source in new[] { typeof(List<string>), typeof(string[]) })
        foreach (Type target in new[] { typeof(IEnumerable<object>), typeof(Array), typeof(List<string>) })
        {
            Func<Type?, bool> assignTo = source.IsAssignableTo;
            Func<Type?, bool> assignFrom = target.IsAssignableFrom;
            Func<Type, bool> subclass = source.IsSubclassOf;
            source.IsAssignableTo(target).Should().Be(assignTo(target));
            target.IsAssignableFrom(source).Should().Be(assignFrom(source));
            source.IsSubclassOf(target).Should().Be(subclass(target));
        }
    }

    [Test]
    public void Inferred_operands_fall_back_for_runtime_types_nulls_and_custom_Type_objects()
    {
        static bool Assign(Type? left, Type? right, bool knownLeft, bool knownRight)
        {
            Type receiver = knownLeft ? typeof(IEnumerable<object>) : left!;
            Type? argument = knownRight ? typeof(List<string>) : right;
            return receiver.IsAssignableFrom(argument);
        }

        Assign(null, null, true, true).Should().BeTrue();
        Assign(null, null, true, false).Should().BeFalse();
        Assign(typeof(IList<int>), null, false, true).Should().BeFalse();
        var delegated = new TypeDelegator(typeof(IComparable));
        Func<Type?, bool> original = delegated.IsAssignableFrom;
        Assign(delegated, typeof(string), false, false).Should().Be(original(typeof(string)));
        Action invalid = () => Assign(null, null, false, true);
        invalid.Should().ThrowExactly<NullReferenceException>();
    }
}
