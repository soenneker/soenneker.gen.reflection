using System;
using System.Text;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class RuntimeInvokeQueryTests
{
    [Test]
    public void Runtime_selection_invokes_the_requested_constructor_and_exact_method_signature()
    {
        static (object target, object? result) Run(int choice, object amount)
        {
            Type type = choice switch
            {
                0 => typeof(MutablePropertyStruct),
                1 => typeof(RuntimeInvokeProbe),
                _ => typeof(StringBuilder)
            };
            var ctor = type.GetConstructor([typeof(int)])!;
            var target = ctor.Invoke([5]);
            if (choice == 2)
                return (target, type.GetMethod("EnsureCapacity", [typeof(int)])!.Invoke(target, [amount]));
            var method = type.GetMethod("Advance", [typeof(int)])!;
            return (target, method.Invoke(target, [amount]));
        }
        var first = Run(0, 2);
        ((MutablePropertyStruct)first.target).Value.Should().Be(7);
        first.result.Should().Be(7);
        Run(1, 2).result.Should().Be(3);
        Run(1, (short)2).result.Should().Be(3);
        Run(2, 20).result.Should().Be(20);
    }
}
