using System;
using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class ConstructorArgumentTests
{
    [Test]
    public void Unregistered_type_flows_into_both_activator_overloads()
    {
        Func<Type, GeneratedTypePlan?> findRegistered = GeneratedReflection.GetPlan;
        Type[] candidates = [typeof(InferredConstructorModel)];
        foreach (var candidate in candidates)
        {
            var alias = candidate;
            findRegistered(alias).Should().BeNull();
            var first = (InferredConstructorModel)Activator.CreateInstance(alias)!;
            ((InferredConstructorModel)Activator.CreateInstance(first.GetType(), 42L)!).Number.Should().Be(42);
            ((InferredConstructorModel)Activator.CreateInstance(alias, (short)7)!).Number.Should().Be(7);
        }
    }

    [Test]
    public void Literal_and_runtime_types_follow_the_same_binder_choices()
    {
        Type type = typeof(OverloadedActivationModel);
        var plan = GeneratedReflection.GetPlan<OverloadedActivationModel>()!;
        Func<Type, object?[]?, object?> original = Activator.CreateInstance;
        foreach (object?[] args in new object?[][] { ["name"], [new object()], [null], [(short)5, "wide"], [6, "exact"] })
        {
            var expected = (OverloadedActivationModel)original(type, args)!;
            ((OverloadedActivationModel)Activator.CreateInstance(type, args)!).Selected.Should().Be(expected.Selected);
            ((OverloadedActivationModel)Activator.CreateInstance(typeof(OverloadedActivationModel), args)!).Selected.Should().Be(expected.Selected);
        }
        plan.TryCreateInstance([5, "exact"], out _).Should().BeTrue();
        plan.TryCreateInstance([(short)5, "wide"], out _).Should().BeFalse();
        Action direct = () => plan.TryCreateInstance([-1, "failed"], out _);
        direct.Should().ThrowExactly<FormatException>();
        Action wrapped = () => Activator.CreateInstance(type, -1, "failed");
        wrapped.Should().ThrowExactly<TargetInvocationException>().WithInnerExceptionExactly<FormatException>();
        Action missing = () => Activator.CreateInstance(type, 1, 2, 3);
        missing.Should().ThrowExactly<MissingMethodException>();
        Expression<Func<object?>> expr = () => Activator.CreateInstance(type, new object[] { "name" });
        ((MethodCallExpression)expr.Body).Method.DeclaringType.Should().Be(typeof(Activator));
    }

    [Test]
    public void Missing_sentinel_keeps_CLR_default_argument_processing()
    {
        var type = typeof(System.Runtime.CompilerServices.StrongBox<object>);
        var plan = GeneratedPlans.GetPlan<System.Runtime.CompilerServices.StrongBox<object>>()!;
        plan.TryCreateInstance([Type.Missing], out _).Should().BeFalse();
        Func<Type, object?[]?, object?> original = Activator.CreateInstance;
        Action expected = () => original(type, [Type.Missing]);
        Action actual = () => Activator.CreateInstance(type, Type.Missing);
        Action literal = () => Activator.CreateInstance(typeof(System.Runtime.CompilerServices.StrongBox<object>), Type.Missing);
        var error = expected.Should().ThrowExactly<ArgumentException>().Which;
        actual.Should().ThrowExactly<ArgumentException>().Which.ParamName.Should().Be(error.ParamName);
        literal.Should().ThrowExactly<ArgumentException>().Which.ParamName.Should().Be(error.ParamName);
    }

    [Test]
    public void Single_interface_constructor_accepts_assignable_values()
    {
        var plan = GeneratedReflection.GetPlan<CollectionActivationModel>()!;
        var list = new ArrayList();
        plan.TryCreateInstance([list], out var result).Should().BeTrue();
        ((CollectionActivationModel)result!).Items.Should().BeSameAs(list);
        Type type = typeof(CollectionActivationModel);
        ((CollectionActivationModel)Activator.CreateInstance(type, list)!).Items.Should().BeSameAs(list);
    }
}
