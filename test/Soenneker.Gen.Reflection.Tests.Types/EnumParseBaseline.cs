namespace Soenneker.Gen.Reflection.Tests.Types;

public static class EnumParseBaseline
{
    public static object Parse(Type type, string input) => Enum.Parse(type, input);

    public static DayOfWeek Typed(string input) => Enum.Parse<DayOfWeek>(input);
}
