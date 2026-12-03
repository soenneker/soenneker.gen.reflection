using System;

namespace Soenneker.Gen.Reflection.Tests;

internal struct BoxedEventTarget
{
    public event Action? Changed;
    public void Raise() => Changed?.Invoke();
}
