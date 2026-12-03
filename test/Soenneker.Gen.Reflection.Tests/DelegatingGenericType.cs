using System;
using System.Reflection;

namespace Soenneker.Gen.Reflection.Tests;

public class DelegatingGenericType(Type definition) : TypeDelegator(definition)
{
    public override Type MakeGenericType(params Type[] typeArguments) => typeof(Guid);
}
