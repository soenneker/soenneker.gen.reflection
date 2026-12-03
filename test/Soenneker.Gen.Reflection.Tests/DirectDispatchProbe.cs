using System;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class DirectDispatchProbe
{
    public int RuntimeCalls { get; private set; }

    [GenerateGenericDispatch]
    public T Build<T>() where T : struct => default;

    [GenerateGenericDispatch(AllowDirectCall = true)]
    public object Build(Type type)
    {
        RuntimeCalls++;
        return Activator.CreateInstance(type)!;
    }
}
