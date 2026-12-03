using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class DelegatingInterfaceType() : TypeDelegator(typeof(QueryContractModel))
{
    public override Type? GetInterface(string name, bool ignoreCase) => typeof(string);
}
