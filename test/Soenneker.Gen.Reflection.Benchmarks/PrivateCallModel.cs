public sealed class PrivateCallModel
{
    private PrivateCallModel(string name, int value) => Result = name.Length + value;

    public int Result { get; }
}
