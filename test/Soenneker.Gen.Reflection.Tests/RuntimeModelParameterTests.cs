using System;
using System.Collections.Generic;
using System.Reflection;
using AwesomeAssertions;
using Soenneker.Gen.Reflection.Tests.Types;

namespace Soenneker.Gen.Reflection.Tests;

public class RuntimeModelParameterTests
{
    private static GeneratedTypePlan? Bind(int mode, [GenerateMemberAccessors] Type model) =>
        GeneratedReflection.GetPlan(model);

    [Test]
    public void Constructed_factories_keep_type_and_method_arguments_together()
    {
        RuntimeModelFactory<Guid>.Get()!.Type.Should().Be(typeof(GenericDestDto<Guid[]>));
        RuntimeModelFactory<Guid>.Get<byte>()!.Type.Should().Be(typeof(GenericSourceDto<KeyValuePair<Guid, byte>>));
        RuntimeModelFactory<int>.Get<long>()!.Type.Should().Be(typeof(GenericSourceDto<KeyValuePair<int, long>>));
        Func<Type, GeneratedTypePlan?> lookup = GeneratedReflection.GetPlan;
        lookup(typeof(GenericSourceDto<KeyValuePair<Guid, long>>)).Should().BeNull();
        RuntimeModelFactory<Guid>.Nested<ushort>.Plan()!.Type.Should().Be(typeof(GenericDestDto<KeyValuePair<Guid, ushort>>));
        RuntimeModelFactory<int>.Nested<uint>.Plan()!.Type.Should().Be(typeof(GenericDestDto<KeyValuePair<int, uint>>));
        lookup(typeof(GenericDestDto<KeyValuePair<Guid, uint>>)).Should().BeNull();
    }

    [Test]
    public void Unannotated_helpers_forward_only_the_model_parameter_across_calls()
    {
        static GeneratedTypePlan? Forward(Type unused, Type selected, int depth)
        {
            Type alias = selected;
            return depth == 0 ? Bind(0, alias) : Forward(unused, selected, depth - 1);
        }
        static GeneratedTypePlan? ViaGeneric<T>() =>
            Forward(selected: typeof(GenericSourceDto<T>), unused: typeof(GenericDestDto<decimal>), depth: 2);

        ViaGeneric<Guid>()!.Type.Should().Be(typeof(GenericSourceDto<Guid>));
        Forward(typeof(GenericDestDto<decimal>), typeof(GenericDestDto<Guid>), 1)!.Type.Should().Be(typeof(GenericDestDto<Guid>));
        Func<Type, GeneratedTypePlan?> registered = GeneratedReflection.GetPlan;
        registered(typeof(GenericDestDto<decimal>)).Should().BeNull();
    }

    [Test]
    public void External_constructor_parameter_discovers_collection_elements_arrays_and_recursive_models()
    {
        var root = GeneratedReflection.GetPlan<ExternalConstructorModel>()!;
        Func<Type, GeneratedTypePlan?> lookup = GeneratedReflection.GetPlan;
        var argument = root.Constructors[0].ParameterTypes[0].GetGenericArguments()[0];
        var array = lookup(argument)!;
        array.TryGetInnermostArrayElement(out var element, out _).Should().BeTrue();
        var child = lookup(element!)!;
        child.TryCreateInstance(out var target).Should().BeTrue();
        child.GetMember("Next", MemberTypes.Property)!.CheckedSetter!(target, target).Should().BeTrue();
        ((ExternalConstructorArgument)target!).Next.Should().BeSameAs(target);
    }

    [Test]
    public void External_root_discovers_nested_models_without_another_registration()
    {
        var root = GeneratedReflection.GetPlan<ComplexSourceDto>()!;
        var member = root.GetMember(nameof(ComplexSourceDto.NestedObject), MemberTypes.Property)!;
        Func<Type, GeneratedTypePlan?> lookup = GeneratedReflection.GetPlan;
        var child = lookup(member.ValueType)!;
        root.TryCreateInstance(out var parentModel).Should().BeTrue();
        child.TryCreateInstance(out var childModel).Should().BeTrue();
        child.GetMember(nameof(NestedObjectDto.NestedId), MemberTypes.Property)!.Setter!(childModel, "nested");
        member.Setter!(parentModel, childModel);
        ((ComplexSourceDto)parentModel!).NestedObject.NestedId.Should().Be("nested");
    }

    [Test]
    public void Annotated_runtime_argument_discovers_external_models_at_the_call_site()
    {
        foreach (bool first in new[] { true, false })
        {
            Type selected = first ? typeof(ExternalSourceDto) : typeof(ExternalDestDto);
            var plan = Bind(model: selected, mode: 1)!;
            plan.Type.Should().Be(selected);
            plan.TryCreateInstance(out var target).Should().BeTrue();
            var id = plan.GetMember("Id", MemberTypes.Property)!;
            id.CheckedSetter!(target, "sample").Should().BeTrue();
            id.Getter!(target).Should().Be("sample");
        }
    }
}
