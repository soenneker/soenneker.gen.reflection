using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class EnumQueryBenchmarks
{
    private Type _type = typeof(DayOfWeek);
    private object _name = "Tuesday";
    private DayOfWeek _value = DayOfWeek.Friday;

    [Benchmark]
    public bool RuntimeNameDefined() => Enum.IsDefined(_type, _name);

    [Benchmark]
    public string? GenericName() => Enum.GetName(_value);

    [Benchmark]
    public DayOfWeek[] TypedValues() => Enum.GetValues<DayOfWeek>();

    private Type _unknown = Type.GetType("System.StringSplitOptions", true)!;

    [Benchmark]
    public bool RuntimeMiss() => Enum.IsDefined(_unknown, _name);

    [Benchmark]
    public DayOfWeek[] GenericHelperValues() => Values<DayOfWeek>();

    private static TEnum[] Values<TEnum>() where TEnum : struct, Enum => Enum.GetValues<TEnum>();

    [Benchmark]
    public string[] RuntimeNames() => _type.GetEnumNames();
}
