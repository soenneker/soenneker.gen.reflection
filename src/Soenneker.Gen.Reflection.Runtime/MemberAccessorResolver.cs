using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection;

/// <summary>Resolves reusable object-based getters and setters for members of a registered declaring type.</summary>
public delegate (Func<object, object?>? Getter, Action<object, object?>? Setter) MemberAccessorResolver(MemberInfo member);
