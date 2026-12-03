using System;

namespace Soenneker.Gen.Reflection.Tests;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ObsoleteTestMarkerAttribute : Attribute { }
