using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;

// Compare identical call sites with SoennekerReflectionInterceptTypeQueries enabled and disabled.
[InProcess, MemoryDiagnoser]
public class TypeRelationshipBenchmarks
{
    private readonly Type _source = typeof(List<string>);
    private readonly Type _interface = typeof(IEnumerable<object>);
    private readonly Type _base = typeof(MulticastDelegate);
    private readonly Type _delegate = typeof(Func<int>);

    private readonly Type[] _mixed = [typeof(List<string>), typeof(List<int>), typeof(string[]), typeof(string)];

    [Benchmark(OperationsPerInvoke = 4)]
    public int MixedAssignable()
    {
        int count = 0;
        foreach (var source in _mixed)
            if (typeof(IEnumerable<object>).IsAssignableFrom(source)) count++;
        return count;
    }

    [Benchmark]
    public bool AssignableFrom() => _interface.IsAssignableFrom(_source);

    [Benchmark]
    public bool AssignableTo() => _source.IsAssignableTo(_interface);

    [Benchmark]
    public bool Subclass() => _delegate.IsSubclassOf(_base);
}
