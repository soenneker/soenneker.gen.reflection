using System;
using BenchmarkDotNet.Attributes;

// Run with SoennekerReflectionInterceptTypeQueries=false and true to compare identical call sites.
[InProcess, MemoryDiagnoser]
public class InferredUnderlyingTypeBenchmarks
{
    private readonly Type _nullable = typeof(long?);
    private readonly Type _enum = typeof(DayOfWeek);

    [Benchmark]
    public Type? NullableUnderlying() => Nullable.GetUnderlyingType(_nullable);

    [Benchmark]
    public Type EnumUnderlying() => Enum.GetUnderlyingType(_enum);

    [Benchmark]
    public TypeCode EnumTypeCode() => Type.GetTypeCode(_enum);
}
