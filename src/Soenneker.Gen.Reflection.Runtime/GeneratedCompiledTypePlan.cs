using System;

namespace Soenneker.Gen.Reflection;

/// <summary>Base for compiler-emitted plans. Exact signatures absent from a generated type have empty lookup implementations.</summary>
public abstract class GeneratedCompiledTypePlan : GeneratedTypePlan
{
    protected GeneratedCompiledTypePlan(Type type, bool hasCompleteInstanceAccessors) : base(type, hasCompleteInstanceAccessors) { }

    public override GeneratedCall? GetMethod(string name, Type first) => null;
    public override GeneratedCall? GetMethod(string name, Type first, Type second) => null;
    public override GeneratedCall? GetMethod(string name, Type first, Type second, Type third) => null;
    public override GeneratedCall? GetMethod(string name, Type first, Type second, Type third, Type fourth) => null;

    public override GeneratedCall? GetConstructor(Type first) => null;
    public override GeneratedCall? GetConstructor(Type first, Type second) => null;
    public override GeneratedCall? GetConstructor(Type first, Type second, Type third) => null;
    public override GeneratedCall? GetConstructor(Type first, Type second, Type third, Type fourth) => null;

    public override GeneratedIndexer? GetIndexer(string name, Type first) => null;
    public override GeneratedIndexer? GetIndexer(string name, Type first, Type second) => null;
    public override GeneratedIndexer? GetIndexer(string name, Type first, Type second, Type third) => null;
    public override GeneratedIndexer? GetIndexer(string name, Type first, Type second, Type third, Type fourth) => null;
}
