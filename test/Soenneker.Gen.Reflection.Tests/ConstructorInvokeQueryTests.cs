using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class ConstructorInvokeQueryTests
{
    [Test]
    public void Direct_and_reused_constructors_preserve_the_selected_signature()
    {
        var ctor = typeof(InvokeConstructorModel).GetConstructor([typeof(int)])!;
        ((InvokeConstructorModel)ctor.Invoke([14])).Text.Should().Be("14");
        ((InvokeConstructorModel)ctor.Invoke([(short)12])).Text.Should().Be("12");
        ((InvokeConstructorModel)typeof(InvokeConstructorModel).GetConstructor(Type.EmptyTypes)!.Invoke(null)).Text.Should().Be("empty");
        ((InvokeConstructorModel)typeof(InvokeConstructorModel).GetConstructor(Array.Empty<Type>())!.Invoke([])).Text.Should().Be("empty");
        ((InvokeConstructorModel)typeof(InvokeConstructorModel).GetConstructor(new Type[0])!.Invoke([])).Text.Should().Be("empty");
        var named = typeof(InvokeConstructorModel).GetConstructor(BindingFlags.Public | BindingFlags.Instance, [typeof(string)])!;
        ((InvokeConstructorModel)named.Invoke(["text"])).Text.Should().Be("text");
        Action badCount = () => ctor.Invoke([]);
        badCount.Should().ThrowExactly<TargetParameterCountException>();
        Action badArgument = () => ctor.Invoke(["wrong"]);
        badArgument.Should().ThrowExactly<ArgumentException>();
    }

    [Test]
    public void Exceptional_constructors_honor_invocation_flags()
    {
        var fail = typeof(InvokeConstructorModel).GetConstructor([typeof(bool)])!;
        Action wrapped = () => fail.Invoke([true]);
        wrapped.Should().ThrowExactly<TargetInvocationException>().WithInnerException<FormatException>();
        Action direct = () => fail.Invoke(BindingFlags.DoNotWrapExceptions, null, [true], null);
        direct.Should().ThrowExactly<FormatException>();
        var selected = typeof(InvokeConstructorModel).GetConstructor([typeof(bool)])!;
        selected = typeof(InvokeConstructorModel).GetConstructor([typeof(string)])!;
        ((InvokeConstructorModel)selected.Invoke(["different"])).Text.Should().Be("different");
    }
}
