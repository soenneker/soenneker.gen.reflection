using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class ArrayAccessBenchmarks
{
    private Array _values = new int[8];
    private Array _references = new string[8];
    private Array _matrix = new int[4, 4];
    private Array _unknown = Array.CreateInstance(Type.GetType("System.Int16", true)!, 8);
    private object _value = 42;

    [Benchmark] public object? ReadInt() => _values.GetValue(3);
    [Benchmark] public void ClearReference() => _references.SetValue(null, 3);
    [Benchmark] public void ClearInt() => _values.SetValue(null, 3);
    [Benchmark] public void WriteInt() => _values.SetValue(_value, 3);
    [Benchmark] public object? ReadReference() => _references.GetValue(3);
    [Benchmark] public void WriteMatrix() => _matrix.SetValue(_value, 1, 2);
    [Benchmark] public object? ReadUnknown() => _unknown.GetValue(3);
}
