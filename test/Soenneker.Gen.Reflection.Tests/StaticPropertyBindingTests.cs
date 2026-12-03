using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class StaticPropertyBindingTests
{
    public static string Current { get; set; } = "";
    public static int Failing => throw new FormatException();

    [Test]
    public void Binds_the_getter_and_reads_its_current_value_on_each_call()
    {
        var getter = GeneratedReflection.ResolveStaticGetter(typeof(StaticPropertyBindingTests).GetProperty(nameof(Current))!)!;
        Current = "first";
        getter().Should().Be("first");
        Current = "second";
        getter().Should().Be("second");
        var failing = GeneratedReflection.ResolveStaticGetter(typeof(StaticPropertyBindingTests).GetProperty(nameof(Failing))!)!;
        Action read = () => failing();
        read.Should().Throw<TargetInvocationException>().WithInnerException<FormatException>();
        GeneratedReflection.ResolveStaticGetter(typeof(PropertyAccessProbe).GetProperty(nameof(PropertyAccessProbe.Number))!).Should().BeNull();
    }
}
