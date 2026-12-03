using System.Collections;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class CollectionActivationModel(ICollection items)
{
    public ICollection Items { get; } = items;
}
