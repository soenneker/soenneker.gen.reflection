using System;

namespace Soenneker.Gen.Reflection;

/// <summary>A declared public event with compiled subscription and removal delegates.</summary>
public sealed class GeneratedEvent : GeneratedDeclaration
{
    public string Name { get; }
    public Type HandlerType { get; }
    public bool IsStatic { get; }
    public Action<object?, Delegate> Add { get; }
    public Action<object?, Delegate> Remove { get; }

    public GeneratedEvent(string name, Type handlerType, bool isStatic, Action<object?, Delegate> add, Action<object?, Delegate> remove)
    {
        Name = name;
        HandlerType = handlerType;
        IsStatic = isStatic;
        Add = add;
        Remove = remove;
    }
}
