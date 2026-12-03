using System;
using BenchmarkDotNet.Attributes;

[InProcess, MemoryDiagnoser]
public class EventHandlerQueryBenchmarks
{
    private readonly BenchmarkEventTarget _target = new();
    private readonly Action _handler = static () => { };

    [Benchmark]
    public int LookupAndSubscribe()
    {
        typeof(BenchmarkEventTarget).GetEvent(nameof(BenchmarkEventTarget.Changed))!.AddEventHandler(_target, _handler);
        return _target.Changes;
    }

    [Benchmark(OperationsPerInvoke = 32)]
    public int ReuseEvent()
    {
        var info = typeof(BenchmarkEventTarget).GetEvent(nameof(BenchmarkEventTarget.Changed))!;
        for (int i = 0; i < 16; i++)
        {
            info.AddEventHandler(_target, _handler);
            info.RemoveEventHandler(_target, _handler);
        }
        return _target.Changes;
    }
}
