using System;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection.Tests.Types;

[InProcess, MemoryDiagnoser]
public class EnumBoxingBenchmarks
{
    private Type _type = typeof(DayOfWeek);
    private int _value = 5;

    [Benchmark(Baseline = true)]
    public object Clr() => EnumBoxingBaseline.Box(_type, _value);

    [Benchmark]
    public object RuntimeType() => Enum.ToObject(_type, _value);

    [Benchmark]
    public object Literal() => Enum.ToObject(typeof(DayOfWeek), _value);
}
