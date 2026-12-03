using System;
using BenchmarkDotNet.Attributes;

[MemoryDiagnoser, InProcess]
public class InterfaceLookupBenchmarks
{
    private readonly Type[] _types = { typeof(InterfaceBenchmarkModel), typeof(PartialInterfaceBenchmarkModel), typeof(string), typeof(InterfaceBenchmarkModel) };
    private readonly Type _type = typeof(InterfaceBenchmarkModel);
    private readonly string _name = new string(nameof(IBenchmarkContract).ToCharArray());

    [Benchmark(OperationsPerInvoke = 4)]
    public int MixedRuntimeTypes()
    {
        int matches = 0;
        foreach (var type in _types)
            if (type.GetInterface(nameof(IBenchmarkContract)) != null) matches++;
        return matches;
    }

    [Benchmark]
    public Type? RuntimeReceiverAndName() => _type.GetInterface(_name);

    [Benchmark]
    public Type? ClrReceiverAndName() => Lookup(_type, _name);

    private static Type? Lookup(Type type, string name) => type.GetInterface(name);

    [Benchmark]
    public Type? RuntimeType() => _type.GetInterface(nameof(IBenchmarkContract));

    [Benchmark]
    public Type? ConstantName() => typeof(InterfaceBenchmarkModel).GetInterface(nameof(IBenchmarkContract));

    [Benchmark]
    public Type? RuntimeName() => typeof(InterfaceBenchmarkModel).GetInterface(_name);
}
