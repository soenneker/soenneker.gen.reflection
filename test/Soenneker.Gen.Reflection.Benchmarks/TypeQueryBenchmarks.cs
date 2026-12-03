using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class TypeQueryBenchmarks
{
    [Benchmark]
    public Type GenericDefinition() => typeof(Dictionary<string, int>).GetGenericTypeDefinition();

    [Benchmark]
    public Type[] GenericArguments() => typeof(Dictionary<string, int>).GetGenericArguments();

    [Benchmark]
    public Type FirstGenericArgument() => typeof(Dictionary<string, int>).GetGenericArguments()[0];

    [Benchmark]
    public Type EnumUnderlyingType() => typeof(DayOfWeek).GetEnumUnderlyingType();
}
