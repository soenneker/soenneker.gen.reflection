using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class MethodNameQueryTests
{
    private const BindingFlags Instance = BindingFlags.Public | BindingFlags.Instance;
    private const BindingFlags Static = BindingFlags.Public | BindingFlags.Static;

    [Test]
    public void Name_lookup_exposes_parameter_metadata_before_the_caller_knows_the_signature()
    {
        var plan = GeneratedReflection.GetPlan<ParameterModel>()!;
        plan.TryGetMethod("Directions", Instance, out var call).Should().BeTrue();
        var reflected = typeof(ParameterModel).GetMethod("Directions")!.GetParameters();
        call!.ParameterCount.Should().Be(reflected.Length);
        for (int i = 0; i < reflected.Length; i++)
        {
            call.GetParameterName(i).Should().Be(reflected[i].Name);
            call.GetParameterType(i).Should().Be(reflected[i].ParameterType);
        }
        plan.TryGetMethod("Missing", Instance, out var missing).Should().BeFalse();
        missing.Should().BeNull();
        plan.TryGetMethod("Directions", Static, out _).Should().BeFalse();
    }

    [Test]
    public void Inheritance_scope_and_overload_selection_preserve_the_declaring_method()
    {
        var plan = GeneratedReflection.GetPlan<DerivedBindingModel>()!;
        plan.TryGetMethod("Twice", Static, out _).Should().BeFalse();
        plan.TryGetMethod("Twice", Static | BindingFlags.FlattenHierarchy, out var twice).Should().BeTrue();
        twice!.Invoke(null, 3).Should().Be(6);
        plan.TryGetMethod("Twice", Static | BindingFlags.DeclaredOnly | BindingFlags.FlattenHierarchy, out _).Should().BeFalse();
        plan.TryGetMethod("Add", Instance, out var ambiguous).Should().BeFalse();
        ambiguous.Should().BeNull();
        plan.TryGetMethod("Add", Instance, 2, out var add).Should().BeTrue();
        add!.Invoke(new DerivedBindingModel(), 2, 3).Should().Be(5);
        plan.TryGetMethod("Add", Instance | BindingFlags.DeclaredOnly, 1, out var declared).Should().BeTrue();
        declared!.Invoke(new DerivedBindingModel(), 2).Should().Be(102);
        plan.TryGetMethod("Add", Instance, -1, out _).Should().BeFalse();
        var derived = GeneratedReflection.GetPlan<AttributeDerivedModel>()!;
        derived.TryGetMethod("Read", Instance, out var read).Should().BeTrue();
        read!.DeclaringType.Should().Be(typeof(AttributeDerivedModel));
        read.Invoke(new AttributeDerivedModel()).Should().Be(2);
        derived.TryGetMethod("Equals", Instance, out var equals).Should().BeTrue();
        equals!.ParameterCount.Should().Be(1);
        derived.TryGetMethod("Equals", Instance | Static | BindingFlags.FlattenHierarchy, out _).Should().BeFalse();
    }
}
