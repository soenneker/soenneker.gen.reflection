using System;

namespace Soenneker.Gen.Reflection;

[Flags]
public enum GeneratedTypeTraits
{
    None = 0,
    Class = 1,
    Interface = 2,
    ValueType = 4,
    Enum = 8,
    Abstract = 16,
    Sealed = 32,
    Primitive = 64,
    Array = 128,
    ConstructedGenericType = 256,
    Delegate = 512
}
