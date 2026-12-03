using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class DescriptorDiscoveryTests
{


    [Test]
    public void Binds_an_open_definition_without_creating_a_closed_MethodInfo()
    {
        var definition = typeof(DescriptorDiscoveredModel).GetMethod(nameof(DescriptorDiscoveredModel.Echo))!;
        var call = GeneratedReflection.ResolveGenericCall(definition, typeof(TimeSpan));
        call.Should().NotBeNull();
        call!.Invoke(new DescriptorDiscoveredModel(0), TimeSpan.Zero).Should().Be(TimeSpan.Zero);
        Type[] arguments = [typeof(Uri)];
        GeneratedReflection.ResolveGenericCall(definition, arguments).Should().NotBeNull();
        arguments[0] = typeof(Version);
        GeneratedReflection.ResolveGenericCall(definition, arguments).Should().BeNull();
        GeneratedReflection.ResolveGenericCall(definition, Type.EmptyTypes).Should().BeNull();
    }

    [Test]
    public void Binds_from_descriptors_without_explicit_model_registration()
    {
        MethodBase constructor = typeof(DescriptorDiscoveredModel).GetConstructor([typeof(int)])!;
        var create = GeneratedReflection.ResolveCall(constructor)!;
        var model = (DescriptorDiscoveredModel)create.Invoke(null, 42)!;
        var read = typeof(DescriptorDiscoveredModel).GetProperty(nameof(model.Value))!.GetMethod!;
        GeneratedReflection.ResolveCall(read)!.Invoke(model).Should().Be(42);

        foreach (var method in typeof(DescriptorDiscoveredModel).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            if (!method.IsGenericMethod)
                GeneratedReflection.ResolveCall(method)!.Invoke(model).Should().Be(42);
    }

    [Test]
    public void Reflectively_closed_method_requests_its_generic_specialization()
    {
        var definition = typeof(DescriptorDiscoveredModel).GetMethod(nameof(DescriptorDiscoveredModel.Echo))!;
        var closed = definition.MakeGenericMethod(typeof(Guid));
        var guid = Guid.NewGuid();
        GeneratedReflection.ResolveCall(closed)!.Invoke(new DescriptorDiscoveredModel(0), guid).Should().Be(guid);
    }
}
