using System;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class RuntimeMemberAccessTests
{
    private sealed class DerivedModel : FastAccessModel
    {
        public new string Value => "derived";
    }

    [Test]
    public void ExceptionsFromTheMethodAreWrappedAndResultCastErrorsPropagate()
    {
        var model = new System.Text.StringBuilder("test");
        Action invoke = () => model.InvokeMethodGen(nameof(model.EnsureCapacity), -1);
        invoke.Should().Throw<System.Reflection.TargetInvocationException>().WithInnerException<ArgumentOutOfRangeException>();
        Action read = () => model.ReadPropertyGen<string>(nameof(model.Length));
        read.Should().Throw<InvalidCastException>();
    }
    [Test]
    public void HiddenPropertiesResolveAgainstTheRuntimeType()
    {
        FastAccessModel model = new DerivedModel();
        Action read = () => model.ReadPropertyGen<string>(nameof(model.Value));
        read.Should().Throw<System.Reflection.AmbiguousMatchException>();
    }

    [Test]
    public void MethodsSupportSpecializedCallsAndRuntimeOverloadResolution()
    {
        var model = new System.Text.StringBuilder("hello");
        model.InvokeMethodGen(nameof(model.Clear)).Should().BeSameAs(model);
        model.InvokeMethodGen(nameof(model.Append), "again").Should().BeSameAs(model);
        model.InvokeMethodGen(nameof(model.EnsureCapacity), 100).Should().Be(model.Capacity);
        model.Capacity.Should().BeGreaterThanOrEqualTo(100);
        model.ToString().Should().Be("again");
    }
    [Test]
    public void KnownMembersSupportReadsAndWrites()
    {
        var model = new FastAccessModel();
        model.WritePropertyGen(nameof(model.Value), 42);
        model.ReadPropertyGen<int>(nameof(model.Value)).Should().Be(42);
        model.WriteFieldGen(nameof(model.Field), 17);
        model.ReadFieldGen<int>(nameof(model.Field)).Should().Be(17);
    }

    [Test]
    public void RuntimeTypesAndNamesUseReflection()
    {
        object model = new FastAccessModel();
        string name = new string(nameof(FastAccessModel.Value).ToCharArray());
        model.WritePropertyGen(name, (short)12);
        model.ReadPropertyGen<int>(name).Should().Be(12);
        object runtimeOnly = new Version(4, 7);
        runtimeOnly.ReadPropertyGen<int>("Minor").Should().Be(7);
        Action missing = () => model.ReadFieldGen<int>("missing");
        missing.Should().Throw<MissingMemberException>();
    }
}
