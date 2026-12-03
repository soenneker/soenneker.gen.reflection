using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class MethodInvokeQueryTests
{
    private readonly MethodInvokeTarget _target = new();

    [Test]
    public void Explicit_invocation_flags_preserve_exception_wrapping_and_binder_fallback()
    {
        var method = typeof(MethodInvokeTarget).GetMethod("Fail")!;
        Action wrap = () => method.Invoke(_target, BindingFlags.Default, null, null, null);
        wrap.Should().ThrowExactly<TargetInvocationException>().WithInnerException<FormatException>();
        Action direct = () => method.Invoke(_target, BindingFlags.DoNotWrapExceptions, null, [], null);
        direct.Should().ThrowExactly<FormatException>();
        typeof(MethodInvokeTarget).GetMethod("Choose", [typeof(int)])!.Invoke(_target, BindingFlags.Default,
            Type.DefaultBinder, [(short)2], System.Globalization.CultureInfo.InvariantCulture).Should().Be("2");
        typeof(MethodInvokeTarget).GetMethod("ReadValue")!.Invoke(new DerivedInvokeTarget(), null).Should().Be(9);
    }

    [Test]
    public void Method_invocation_preserves_overloads_binder_conversions_and_target_validation()
    {
        var method = typeof(MethodInvokeTarget).GetMethod("Choose", [typeof(int)])!;
        method.Invoke(_target, [7]).Should().Be("7");
        method.Invoke(_target, [(short)12]).Should().Be("12");
        typeof(MethodInvokeTarget).GetMethod("Choose", new[] { typeof(string) })!.Invoke(_target, [null]).Should().Be("null");
        Action badTarget = () => method.Invoke(new object(), [1]);
        badTarget.Should().ThrowExactly<TargetException>();
        Action wrongCount = () => method.Invoke(_target, []);
        wrongCount.Should().ThrowExactly<TargetParameterCountException>();
    }

    [Test]
    public void Virtual_static_and_throwing_calls_match_the_CLR()
    {
        var read = typeof(AttributeBaseModel).GetMethod("Read")!;
        read.Invoke(new AttributeDerivedModel(), null).Should().Be(2);
        typeof(DelegateBindingModel).GetMethod("Twice")!.Invoke(new object(), [6]).Should().Be(12);
        Action fail = () => typeof(MethodInvokeTarget).GetMethod("Fail")!.Invoke(_target, []);
        fail.Should().ThrowExactly<TargetInvocationException>().WithInnerException<FormatException>();
    }

    [Test]
    public void A_reassigned_method_descriptor_keeps_its_runtime_target()
    {
        var method = typeof(MethodInvokeTarget).GetMethod("Choose", [typeof(int)])!;
        method = typeof(DelegateBindingModel).GetMethod("Twice")!;
        method.Invoke(null, [7]).Should().Be(14);
    }
}
