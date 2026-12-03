using System;
using System.Linq.Expressions;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class DelegateInvocationTests
{
    [Test]
    public void Typed_calls_preserve_multicast_order_void_results_and_exception_wrapping()
    {
        int seen = 0;
        Func<int, int> callback = value => seen += value;
        callback += value => seen + value;
        object?[] args = [3];
        callback.DynamicInvoke(args).Should().Be(6);
        seen.Should().Be(3);
        Action action = () => seen++;
        action.DynamicInvoke(null).Should().BeNull();
        seen.Should().Be(4);
        Func<int> throws = () => throw new FormatException();
        Action invoke = () => throws.DynamicInvoke();
        invoke.Should().ThrowExactly<TargetInvocationException>().WithInnerExceptionExactly<FormatException>();
        Expression<Func<object?>> tree = () => callback.DynamicInvoke(args);
        ((MethodCallExpression)tree.Body).Method.DeclaringType.Should().Be(typeof(Delegate));
    }

    [Test]
    public void Runtime_signatures_and_fallback_match_CLR_binding()
    {
        var plan = GeneratedPlans.GetPlan<Func<int, int>>()!;
        Delegate erased = (Func<int, int>)(value => value + 1);
        Func<object?[]?, object?> original = erased.DynamicInvoke;
        foreach (object?[]? args in new object?[]?[] { [8], [(short)8], [null], ["8"], [Type.Missing], [], null })
            Observe(() => erased.DynamicInvoke(args)).Should().Be(Observe(() => original(args)));
        plan.TryDynamicInvoke(erased, [8], out var result).Should().BeTrue();
        result.Should().Be(9);
        plan.TryDynamicInvoke(erased, [(short)8], out _).Should().BeFalse();
        Delegate? missing = null;
        (missing?.DynamicInvoke()).Should().BeNull();
        Action nullReceiver = () => missing!.DynamicInvoke();
        nullReceiver.Should().ThrowExactly<NullReferenceException>();
    }

    [Test]
    public void Variant_reference_delegates_use_the_actual_signature()
    {
        Action<object> accept = _ => { };
        Action<string> variant = accept;
        variant.DynamicInvoke(1).Should().BeNull();
        Func<int?, int?> nullable = value => value;
        object box = 5;
        object?[] args = [box];
        nullable.DynamicInvoke(args).Should().Be(5);
        ReferenceEquals(box, args[0]).Should().BeFalse();
        Func<int?, int?> failure = _ => throw new FormatException();
        args[0] = box;
        Action invoke = () => failure.DynamicInvoke(args);
        invoke.Should().ThrowExactly<TargetInvocationException>();
        ReferenceEquals(box, args[0]).Should().BeTrue();
        nullable.DynamicInvoke(new object?[] { null }).Should().BeNull();
    }

    [Test]
    public void Ref_and_out_slots_are_written_only_after_successful_return()
    {
        RefInvocation success = (ref int value, out string text) => { value++; text = "returned"; };
        RefInvocation failure = (ref int value, out string text) => { value++; text = "failed"; throw new InvalidOperationException(); };
        foreach (var callback in new[] { success, failure })
        {
            Func<object?[]?, object?> original = callback.DynamicInvoke;
            foreach (var input in new object?[][] { [null, null], [2, "original"], [(short)2, "original"], [2, 3] })
            {
                var expected = (object?[])input.Clone();
                var actual = (object?[])input.Clone();
                Observe(() => callback.DynamicInvoke(actual)).Should().Be(Observe(() => original(expected)));
                actual.Should().Equal(expected);
            }
        }
        var plan = GeneratedPlans.GetPlan<RefInvocation>()!;
        object?[] slots = [null, null];
        plan.TryDynamicInvoke(success, slots, out _).Should().BeTrue();
        slots.Should().Equal(1, "returned");
    }

    private static object? Observe(Func<object?> invoke)
    {
        try { return invoke(); }
        catch (Exception e) { return (e.GetType(), (e as ArgumentException)?.ParamName); }
    }
}
