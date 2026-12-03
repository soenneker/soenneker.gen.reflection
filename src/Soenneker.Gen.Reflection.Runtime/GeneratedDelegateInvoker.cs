using System;

namespace Soenneker.Gen.Reflection;

/// <summary>Invokes a delegate using a compiler-emitted signature. False indicates CLR argument binding is required.</summary>
public delegate bool GeneratedDelegateInvoker(Delegate callback, object?[]? arguments, out object? result);
