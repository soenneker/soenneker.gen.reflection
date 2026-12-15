namespace Soenneker.Gen.Reflection.Tests.Types;

public class ComplexSourceDto
{
    public string Id { get; set; } = default!;
    public string Name { get; set; } = default!;
    public int Value { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsActive { get; set; }
    public NestedObjectDto NestedObject { get; set; } = default!;
    public List<string> Tags { get; set; } = [];
}

public class NestedObjectDto
{
    public string NestedId { get; set; } = default!;
    public string NestedName { get; set; } = default!;
}

