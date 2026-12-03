using System;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class DelegateBindingTests
{
    [Test]
    public void Ref_and_out_arguments_update_the_callers_variables()
    {
        var adjust = (AdjustValue)Delegate.CreateDelegate(typeof(AdjustValue), typeof(DelegateBindingModel), "Adjust");
        int value = 3;
        adjust(ref value, out int previous);
        value.Should().Be(4);
        previous.Should().Be(3);
    }

    [Test]
    public void Overloads_and_reference_variance_preserve_the_original_method_and_delegate_type()
    {
        var owner = typeof(DelegateBindingModel);
        Func<Type, Type, string, Delegate> original = Delegate.CreateDelegate;
        Type[] signatures = [typeof(Func<int, string>), typeof(Func<long, string>), typeof(Func<string, string>)];
        foreach (var signature in signatures)
        {
            var bound = Delegate.CreateDelegate(signature, owner, "Format");
            bound.Equals(original(signature, owner, "Format")).Should().BeTrue();
        }
        Func<Type, Type, string, bool, bool, Delegate?> tryOriginal = Delegate.CreateDelegate;
        var variant = Delegate.CreateDelegate(typeof(Func<string, object>), owner, "Describe", false, false);
        Equals(variant, tryOriginal(typeof(Func<string, object>), owner, "Describe", false, false)).Should().BeTrue();
        var overlapping = Delegate.CreateDelegate(typeof(Func<string, string>), owner, "Prefer");
        overlapping.Equals(original(typeof(Func<string, string>), owner, "Prefer")).Should().BeTrue();
        Delegate.CreateDelegate(typeof(Func<int, object>), owner, "Describe", false, false).Should().BeNull();
    }

    [Test]
    public void Named_binding_preserves_target_method_identity_and_fresh_delegates()
    {
        var owner = typeof(DelegateBindingModel);
        Func<Type, Type, string, Delegate> original = Delegate.CreateDelegate;
        var model = new DelegateBindingModel { Offset = 3 };
        var bound = (Func<int, int>)Delegate.CreateDelegate(typeof(Func<int, int>), model, nameof(DelegateBindingModel.Add));
        bound.Target.Should().BeSameAs(model);
        bound(4).Should().Be(7);
        var two = (Func<int, int, int>)Delegate.CreateDelegate(typeof(Func<int, int, int>), model, "Add");
        two(2, 4).Should().Be(9);
        DelegateBindingModel derived = new DerivedBindingModel();
        var hidden = (Func<int, int>)Delegate.CreateDelegate(typeof(Func<int, int>), derived, "Add");
        hidden(4).Should().Be(104);
        var expected = original(typeof(Func<int, int>), owner, "Twice");
        for (var i = 0; i < 2; i++)
        {
            var next = Delegate.CreateDelegate(typeof(Func<int, int>), owner, "Twice", false);
            (next.Method == expected.Method).Should().BeTrue();
            next.Should().NotBeSameAs(expected);
            next.Equals(expected).Should().BeTrue();
            expected = next;
        }
        var literal = (Func<int, int>)Delegate.CreateDelegate(typeof(Func<int, int>), typeof(DelegateBindingModel), "Twice");
        literal(5).Should().Be(10);
    }

    [Test]
    public void Runtime_binding_respects_failure_flags_and_null_targets()
    {
        Type callback = typeof(Func<int, int>);
        var owner = typeof(DelegateBindingModel);
        var bound = Delegate.CreateDelegate(callback, owner, "Twice", false, false);
        bound.Should().NotBeNull();
        callback = typeof(Action);
        Delegate.CreateDelegate(callback, owner, "Twice", false, false).Should().BeNull();
        Action failed = () => Delegate.CreateDelegate(callback, owner, "Twice", false, true);
        failed.Should().ThrowExactly<ArgumentException>();
        DelegateBindingModel? model = null;
        Action missing = () => Delegate.CreateDelegate(typeof(Func<int,int>), model!, "Add");
        missing.Should().ThrowExactly<ArgumentNullException>();
    }
}
