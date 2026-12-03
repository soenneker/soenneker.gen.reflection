using System;

namespace Soenneker.Gen.Reflection.Tests;

public class EventQueryTarget
{
    public event Action? Changed;
    public static event Action Fault { add => throw new FormatException(); remove => throw new FormatException(); }
    public void Raise() => Changed?.Invoke();
}
