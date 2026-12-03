using System;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection.Tests.Types;

[InProcess, MemoryDiagnoser]
public class EnumParseBenchmarks
{
    private readonly Type _type = typeof(DayOfWeek);
    private string _input = null!;

    [Params("Thursday", "4")]
    public string Input { get; set; } = null!;

    [GlobalSetup]
    public void Setup() => _input = new string(Input.AsSpan());

    [Benchmark(Baseline = true)]
    public object ClrRuntime() => EnumParseBaseline.Parse(_type, _input);

    [Benchmark]
    public object GeneratedRuntime() => Enum.Parse(_type, _input);

    [Benchmark]
    public DayOfWeek ClrTyped() => EnumParseBaseline.Typed(_input);

    [Benchmark]
    public DayOfWeek GeneratedTyped() => Enum.Parse<DayOfWeek>(_input);
}
