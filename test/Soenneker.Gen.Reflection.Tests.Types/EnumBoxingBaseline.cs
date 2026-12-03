namespace Soenneker.Gen.Reflection.Tests.Types;

public static class EnumBoxingBaseline
{
    public static object Box(Type type, int value) => Enum.ToObject(type, value);
}
