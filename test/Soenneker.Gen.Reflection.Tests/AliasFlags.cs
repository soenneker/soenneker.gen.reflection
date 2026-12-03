using System;

namespace Soenneker.Gen.Reflection.Tests;

[Flags]
public enum AliasFlags : sbyte
{
    All = -1,
    First = 1,
    FirstAlias = 1,
    Second = 2
}
