using System;

namespace Soenneker.Gen.Reflection.Tests;

internal static class FailingFieldInitializer
{
    public static int Number;
    static FailingFieldInitializer() => throw new FormatException();
}
