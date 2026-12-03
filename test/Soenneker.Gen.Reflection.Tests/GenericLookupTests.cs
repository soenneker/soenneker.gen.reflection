using System;
using AwesomeAssertions;

[assembly: Soenneker.Gen.Reflection.GenerateMemberAccessors(typeof(Soenneker.Gen.Reflection.Tests.RuntimeBridgeModel))]

namespace Soenneker.Gen.Reflection.Tests;

public class GenericLookupTests
{
    private static readonly Type StructCandidate = typeof(BridgeChoice);

    [Test]
    public void Constrained_bridge_discovers_possible_local_values()
    {
        var host = new GenericLookupModel();
        foreach (bool valid in new[] { true, false })
        {
            Type choice = typeof(string);
            if (valid) choice = StructCandidate;
            var alias = choice;
            if (valid)
                host.StructOnly(alias).Should().Be(typeof(BridgeChoice));
            else
            {
                Action invalid = () => host.StructOnly(alias);
                invalid.Should().ThrowExactly<MissingMethodException>();
            }
        }
    }

    [Test]
    public void Literal_signature_generates_only_the_requested_closed_overload()
    {
        var model = new GenericLookupModel();
        var call = GeneratedReflection.GetGenericMethod(typeof(GenericLookupModel), nameof(GenericLookupModel.Pair),
            [typeof(int), typeof(string)], [typeof(int), typeof(string)]);
        call.Should().NotBeNull();
        call!.Invoke(model, 7, "ok").Should().Be("7:ok");
        Type[] generic = [typeof(int), typeof(string)];
        GeneratedReflection.GetGenericMethod(typeof(GenericLookupModel), nameof(GenericLookupModel.Pair), generic,
            [typeof(string)]).Should().BeNull();
    }

    [Test]
    public void Runtime_bridge_uses_registered_model_without_a_closed_generic_call()
    {
        var host = new GenericLookupModel();
        Type model = typeof(RuntimeBridgeModel);
        host.Identify(model).Should().Be(model);
        GeneratedReflection.TryInvokeGeneric(typeof(GenericLookupModel), nameof(GenericLookupModel.Identify),
            Type.GetType("System.IO.BufferedStream", true)!, host, out _).Should().BeFalse();
    }

    [Test]
    public void Successful_null_and_thrown_target_are_distinct_from_missing_specialization()
    {
        var host = new GenericLookupModel();
        GeneratedReflection.TryInvokeGeneric(typeof(GenericLookupModel), nameof(GenericLookupModel.Nothing), typeof(int), host, out _).Should().BeTrue();
        GeneratedReflection.GetGenericMethod(typeof(GenericLookupModel), nameof(GenericLookupModel.StructOnly), typeof(int)).Should().NotBeNull();
        GeneratedReflection.GetGenericMethod(typeof(GenericLookupModel), nameof(GenericLookupModel.StructOnly), typeof(string)).Should().BeNull();
        GeneratedReflection.GetGenericMethod(typeof(GenericLookupModel), nameof(GenericLookupModel.Fail), typeof(int)).Should().NotBeNull();
        var plan = GeneratedPlans.GetPlan<GenericLookupModel>()!;
        plan.TryInvokeGeneric(nameof(GenericLookupModel.Nothing), typeof(int), host, out var result).Should().BeTrue();
        result.Should().BeNull();
        Action action = () => GeneratedReflection.TryInvokeGeneric(typeof(GenericLookupModel), nameof(GenericLookupModel.Fail), typeof(int), host, out _);
        action.Should().ThrowExactly<FormatException>();
    }
}
