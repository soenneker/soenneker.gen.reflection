using System.Collections.Generic;

namespace Soenneker.Gen.Reflection.Tests.Types;

public sealed class ExternalConstructorModel
{
    public int Count { get; }

    public ExternalConstructorModel(List<ExternalConstructorArgument[]> groups) => Count = groups.Count;
}
