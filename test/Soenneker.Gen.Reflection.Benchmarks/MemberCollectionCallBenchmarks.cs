using System;
using System.Collections.Generic;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using Soenneker.Gen.Reflection;

[InProcess, MemoryDiagnoser]
public class MemberCollectionCallBenchmarks : IGeneratedTypeVisitor<Action<object, int>>
{
    public List<int> Values { get; } = new(32);
    private MethodInfo _add = null!;
    private Action<object, int> _compiled = null!;
    private Action<List<int>, int> _bound = null!;
    private readonly object?[] _arguments = new object?[1];

    Action<object, int> IGeneratedTypeVisitor<Action<object, int>>.Visit<T>() =>
        static (target, value) => ((List<T>)target).Add((T)(object)value);

    [GlobalSetup]
    public void Setup()
    {
        _add = typeof(List<int>).GetMethod("Add", [typeof(int)])!;
        _bound = _add.CreateDelegate<Action<List<int>, int>>();
        var member = GeneratedReflection.GetPlan<MemberCollectionCallBenchmarks>()!.GetMember(nameof(Values), MemberTypes.Property)!;
        if (member.GenericTypeDefinition != typeof(List<>) || !member.TryVisitGenericArguments(this, out _compiled))
            throw new InvalidOperationException();
        Generated();
        if (Values.Count != 32 || Values[31] != 31) throw new InvalidOperationException();
    }

    [Benchmark(Baseline = true)]
    public void HeldMethodInfo()
    {
        Values.Clear();
        for (int i = 0; i < 32; i++)
        {
            _arguments[0] = i;
            _add.Invoke(Values, _arguments);
        }
    }

    [Benchmark]
    public void BoundDelegate()
    {
        Values.Clear();
        for (int i = 0; i < 32; i++)
            _bound(Values, i);
    }

    [Benchmark]
    public void Generated()
    {
        Values.Clear();
        for (int i = 0; i < 32; i++)
            _compiled(Values, i);
    }
}
