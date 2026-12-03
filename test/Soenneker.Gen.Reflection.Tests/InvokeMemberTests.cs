using System;
using System.Reflection;
using System.Globalization;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class InvokeMemberTests
{
    [Test]
    public void Overload_selection_matches_the_CLR_for_exact_covariant_and_ambiguous_arguments()
    {
        var model = new InvokeMemberModel();
        var type = typeof(InvokeMemberModel);
        object?[][] cases = [[], [new object()], ["hello"], [Array.Empty<string>()], [Array.Empty<object>()], [new Version()]];
        foreach (var args in cases)
        {
            object? expected = Original(type, "Classify", model, args);
            type.InvokeMember("Classify", BindingFlags.InvokeMethod, null, model, args).Should().Be(expected);
        }

        Action ambiguous = () => type.InvokeMember("Ambiguous", BindingFlags.InvokeMethod, null, model, [3]);
        ambiguous.Should().ThrowExactly<AmbiguousMatchException>();
        Action ambiguousNull = () => type.InvokeMember("Ambiguous", BindingFlags.InvokeMethod, null, model, [null]);
        ambiguousNull.Should().ThrowExactly<AmbiguousMatchException>();
    }

    private static object? Original(Type type, string name, object model, object?[] args) =>
        type.InvokeMember(name, BindingFlags.InvokeMethod, null, model, args);

    [Test]
    public void Late_bound_method_calls_preserve_argument_order_return_values_and_overload_resolution()
    {
        var model = new InvokeMemberModel();
        var type = typeof(InvokeMemberModel);
        type.InvokeMember("Assign", BindingFlags.InvokeMethod, null, model, [4L]).Should().BeNull();
        model.Number.Should().Be(4);
        type.InvokeMember("Add", BindingFlags.InvokeMethod, null, model, [3, 5L]).Should().Be(8L);
        type.InvokeMember("Add", BindingFlags.InvokeMethod, null, model, [(short)3, 5]).Should().Be(8L);
        var culture = CultureInfo.InvariantCulture;
        type.InvokeMember("Add", BindingFlags.InvokeMethod, null, model, [3, 5L], culture).Should().Be(8L);
        type.InvokeMember("Overloaded", BindingFlags.InvokeMethod, null, model, modifiers: null,
            culture: culture, namedParameters: null, args: ["abcd"]).Should().Be(4);
        type.InvokeMember("Add", BindingFlags.InvokeMethod, null, model, [5L, 3], null, culture, ["second", "first"]).Should().Be(8L);
        type.InvokeMember("Overloaded", BindingFlags.InvokeMethod, null, model, ["abc"]).Should().Be(3);
    }

    [Test]
    public void Late_bound_property_and_field_access_preserve_binder_and_exception_behavior()
    {
        var model = new InvokeMemberModel();
        var type = typeof(InvokeMemberModel);
        type.InvokeMember("Number", BindingFlags.SetField, null, model, [42L]).Should().BeNull();
        type.InvokeMember("Number", BindingFlags.GetField, null, model, []).Should().Be(42L);
        type.InvokeMember("Number", BindingFlags.SetField, null, model, [(short)3]);
        model.Number.Should().Be(3);
        type.InvokeMember("Text", BindingFlags.SetProperty, null, null, ["hello"]);
        type.InvokeMember("Text", BindingFlags.GetProperty, null, null, null).Should().Be("hello");
        type.InvokeMember("Text", BindingFlags.SetProperty, null, null, [null]);
        InvokeMemberModel.Text.Should().BeNull();
        Action fails = () => type.InvokeMember("Fails", BindingFlags.GetProperty, null, model, null);
        fails.Should().ThrowExactly<TargetInvocationException>().WithInnerExceptionExactly<InvalidOperationException>();
        Action wrong = () => type.InvokeMember("Number", BindingFlags.GetField, null, new object(), null);
        wrong.Should().ThrowExactly<ArgumentException>();
        type = typeof(string);
        type.InvokeMember("Length", BindingFlags.GetProperty, null, "hello", []).Should().Be(5);
    }
}
