public sealed class RuntimeInvokeTarget(string text)
{
    public int Reads { get; private set; }

    public string Read()
    {
        Reads++;
        return text;
    }
}
