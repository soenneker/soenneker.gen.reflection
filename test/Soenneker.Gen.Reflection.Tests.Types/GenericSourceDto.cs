namespace Soenneker.Gen.Reflection.Tests.Types;

public class GenericSourceDto<T>
{
    public T Value { get; set; } = default!;
    public string Id { get; set; } = default!;
    public List<T> Items { get; set; } = [];
}

