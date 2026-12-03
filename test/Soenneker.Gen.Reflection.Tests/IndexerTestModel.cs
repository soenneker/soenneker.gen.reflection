using System.Runtime.CompilerServices;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class IndexerTestModel
{
    public int Value { get; private set; }
    [IndexerName("Cell")]
    public int this[int row, int column]
    {
        get => Value + row + column;
        set => Value = value - row - column;
    }

    [IndexerName("Cell")]
    public string this[string key] => key + Value;
}
