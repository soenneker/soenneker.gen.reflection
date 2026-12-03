using System;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class QueryTypeSource<T> where T : struct
{
    internal Type Selected { get; set; } = typeof(T?);
    internal int Reads { get; private set; }

    internal Type Element
    {
        get
        {
            Reads++;
            return typeof(T[]);
        }
    }
}
