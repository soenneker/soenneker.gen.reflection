namespace Soenneker.Gen.Reflection.Tests;

internal sealed class DescriptorDiscoveredModel
{
    public DescriptorDiscoveredModel(int value) => Value = value;
    public int Value { get; }
    public T Echo<T>(T value) => value;
    public int Read() => Value;
}
