using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class ConstructorSignatureTests
{
    [Test]
    public void Signature_queries_cover_public_overloads_private_constructors_and_byrefs()
    {
        var plan = GeneratedReflection.GetPlan<InvokeConstructorModel>()!;
        plan.HasPublicConstructor().Should().BeTrue();
        plan.HasPublicConstructor(typeof(int)).Should().BeTrue();
        plan.HasPublicConstructor(typeof(long)).Should().BeFalse();
        plan.HasPublicConstructor(typeof(short)).Should().BeFalse();
        plan.HasPublicConstructor(new TypeDelegator(typeof(int))).Should().BeFalse();
        var byRef = GeneratedReflection.GetPlan<RefConstructorModel>()!;
        byRef.HasPublicConstructor(typeof(int).MakeByRefType()).Should().BeTrue();
        byRef.HasPublicConstructor(typeof(int)).Should().BeFalse();
    }

    [Test]
    public void Implicit_struct_initialization_and_incomplete_partial_metadata_match_their_contracts()
    {
        GeneratedReflection.GetPlan<IndexedStruct>()!.HasPublicConstructor().Should().BeFalse();
        GeneratedReflection.GetPlan<PartialBaseCandidate>()!.HasPublicConstructor(typeof(int)).Should().BeNull();
    }
}
