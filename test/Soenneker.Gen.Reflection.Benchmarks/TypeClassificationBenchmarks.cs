using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class TypeClassificationBenchmarks
{
    private readonly Type[] _types = { typeof(int?), typeof(string), typeof(long?), typeof(int) };

    private readonly Type[] _enums = { typeof(DayOfWeek), typeof(TypeCode), typeof(System.Reflection.BindingFlags), typeof(EnvironmentVariableTarget) };

    [Benchmark(OperationsPerInvoke = 4)]
    public int RuntimeEnum()
    {
        int count = 0;
        foreach (var type in _enums)
            if (Enum.GetUnderlyingType(type) == typeof(int)) count++;
        return count;
    }

    [Benchmark]
    public Type? LiteralNullable() => Nullable.GetUnderlyingType(typeof(int?));

    [Benchmark]
    public Type LiteralEnum() => Enum.GetUnderlyingType(typeof(DayOfWeek));

    [Benchmark]
    public TypeCode LiteralTypeCode() => Type.GetTypeCode(typeof(DayOfWeek));

    [Benchmark(OperationsPerInvoke = 4)]
    public int RuntimeNullable()
    {
        int count = 0;
        foreach (var type in _types)
            if (Nullable.GetUnderlyingType(type) != null) count++;
        return count;
    }
}
