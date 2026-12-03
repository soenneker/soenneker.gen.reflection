using System;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class ThrowingActivationModel
{
    public ThrowingActivationModel() => throw new FormatException();
}
