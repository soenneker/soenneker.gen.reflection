using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection;

/// <summary>Describes the literal constants declared on an enum type.</summary>
public interface IGeneratedEnum
{
    /// <summary>The integer type used to store each value.</summary>
    Type UnderlyingType { get; }
    /// <summary>Whether the enum declares FlagsAttribute.</summary>
    bool IsFlags { get; }
    /// <summary>Declared names in unsigned value order, retaining aliases.</summary>
    IReadOnlyList<string> Names { get; }
    /// <summary>Returns the boxed value at the corresponding position in Names.</summary>
    object GetValue(int index);
}
