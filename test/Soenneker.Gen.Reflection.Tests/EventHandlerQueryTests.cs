using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class EventHandlerQueryTests
{
    [Test]
    public void Runtime_selected_event_modifies_the_subscription_on_the_original_target()
    {
        foreach (bool boxed in new[] { true, false })
        {
            Type type = boxed ? typeof(BoxedEventTarget) : typeof(EventQueryTarget);
            object target = boxed ? new BoxedEventTarget() : new EventQueryTarget();
            var info = type.GetEvent("Changed")!;
            int calls = 0;
            Action listener = () => calls++;
            void Raise()
            {
                if (boxed) ((BoxedEventTarget)target).Raise();
                else ((EventQueryTarget)target).Raise();
            }
            info.AddEventHandler(target, listener);
            Raise();
            info.RemoveEventHandler(target, listener);
            Raise();
            calls.Should().Be(1);
        }
    }

    [Test]
    public void Reused_event_preserves_subscription_null_and_removal()
    {
        var target = new EventQueryTarget();
        var info = typeof(EventQueryTarget).GetEvent(nameof(EventQueryTarget.Changed))!;
        int calls = 0;
        Action callback = () => calls++;
        info.AddEventHandler(target, callback);
        info.AddEventHandler(target, null);
        target.Raise();
        info.RemoveEventHandler(target, callback);
        target.Raise();
        calls.Should().Be(1);
        Action wrongTarget = () => info.AddEventHandler(new object(), callback);
        wrongTarget.Should().ThrowExactly<TargetException>();
        Action wrongHandler = () => info.RemoveEventHandler(target, (Func<int>)(() => 0));
        wrongHandler.Should().ThrowExactly<ArgumentException>();
    }

    [Test]
    public void Static_accessors_ignore_target_and_wrap_user_exceptions()
    {
        var info = typeof(EventQueryTarget).GetEvent("Fault", BindingFlags.Public | BindingFlags.Static)!;
        Action add = () => info.AddEventHandler(new object(), null);
        Action remove = () => info.RemoveEventHandler(null, null);
        add.Should().ThrowExactly<TargetInvocationException>().WithInnerException<FormatException>();
        remove.Should().ThrowExactly<TargetInvocationException>().WithInnerException<FormatException>();
    }
}
