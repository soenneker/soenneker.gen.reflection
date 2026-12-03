using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class ParameterMetadataTests
{
    [Test]
    public void Parameters_match_reflection_including_boxed_defaults_and_missing_values()
    {
        var plan = GeneratedPlans.GetPlan<ParameterModel>()!;
        var runtime = typeof(ParameterModel);
        Compare(plan.GetConstructor(typeof(int))!, runtime.GetConstructors().Single());
        foreach (string name in new[] { "Defaults", "Directions", "Optional", "MetadataDefaults" })
        {
            var expected = runtime.GetMethod(name)!;
            Compare(plan.GetMethod(name, expected.GetParameters().Select(p => p.ParameterType).ToArray())!, expected);
        }
    }

    [Test]
    public void Constructor_queries_preserve_table_order_and_distinguish_byref_parameters()
    {
        var plan = GeneratedPlans.GetPlan<ConstructorQueryModel>()!;
        plan.HasCompletePublicConstructors.Should().BeTrue();
        plan.HasCompleteInstanceConstructors.Should().BeFalse();
        plan.GetConstructorByGenericParameter(typeof(IEnumerable<>)).Should().BeSameAs(plan.GetConstructor(typeof(IEnumerable<int>)));
        plan.GetConstructorByGenericParameter(typeof(List<>)).Should().BeNull();
        plan.GetConstructorByGenericParameter(typeof(IDictionary<,>)).Should().BeNull();
        plan.GetFirstConstructorWithoutGenericParameter(typeof(Func<>)).Should().BeSameAs(plan.GetConstructor(typeof(List<int>).MakeByRefType()));
        plan.GetFirstConstructorWithoutGenericParameter(typeof(IEnumerable<>)).Should().BeSameAs(plan.Constructors[0]);
        plan.GetFirstConstructorWithoutGenericParameter(typeof(List<>))!.HasByRefParameters.Should().BeTrue();
        GeneratedPlans.GetPlan<ParameterModel>()!.HasCompleteInstanceConstructors.Should().BeTrue();
    }

    private static void Compare(GeneratedCall call, MethodBase member)
    {
        call.HasByRefParameters.Should().Be(member.GetParameters().Any(p => p.ParameterType.IsByRef));
        foreach (ParameterInfo parameter in member.GetParameters())
        {
            var actual = call.GetParameter(parameter.Position);
            actual.Position.Should().Be(parameter.Position);
            actual.Name.Should().Be(parameter.Name);
            actual.ParameterType.Should().Be(parameter.ParameterType);
            actual.GenericTypeDefinition.Should().Be(parameter.ParameterType.IsGenericType ? parameter.ParameterType.GetGenericTypeDefinition() : null);
            actual.IsOptional.Should().Be(parameter.IsOptional, parameter.Name);
            actual.IsIn.Should().Be(parameter.IsIn, parameter.Name);
            actual.IsOut.Should().Be(parameter.IsOut, parameter.Name);
            actual.HasDefaultValue.Should().Be(parameter.HasDefaultValue, parameter.Name);
            actual.DefaultValue?.GetType().Should().Be(parameter.DefaultValue?.GetType(), parameter.Name);
            actual.DefaultValue.Should().Be(parameter.DefaultValue, parameter.Name);
        }
        Action beyondEnd = () => call.GetParameter(member.GetParameters().Length);
        beyondEnd.Should().Throw<ArgumentOutOfRangeException>();
    }
}
