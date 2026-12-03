namespace Soenneker.Gen.Reflection.Tests;

internal sealed class RuntimeInvokeProbe(int initial)
{
    public int Advance(int amount) => initial - amount;
    public int Advance(string amount) => amount.Length;
}
