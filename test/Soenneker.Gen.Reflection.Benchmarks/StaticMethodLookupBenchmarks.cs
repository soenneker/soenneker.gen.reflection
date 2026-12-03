using System;
using System.Reflection;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class StaticMethodLookupBenchmarks
{
    private readonly Type _owner = typeof(StaticMethodLookupBenchmarks);

    public static int Parse(int value) => value;

    [GlobalSetup]
    public void Setup()
    {
        Func<string, MethodInfo?> original = _owner.GetMethod;
        if (!ReferenceEquals(Lookup(), original(nameof(Parse))) || ParameterCount() != 1 || MissingProperty() != null)
            throw new InvalidOperationException();
    }

    [Benchmark]
    public MethodInfo? Lookup() => _owner.GetMethod(nameof(Parse));

    [Benchmark]
    public int ParameterCount() => typeof(StaticMethodLookupBenchmarks).GetMethod(nameof(Parse))!.GetParameters().Length;

    [Benchmark]
    public PropertyInfo? MissingProperty() => _owner.GetProperty("Missing");
}
