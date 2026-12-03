namespace Soenneker.Gen.Reflection.Tests;

internal class DelegateBindingModel
{
    public int Offset { get; set; }
    public int Add(int value) => Offset + value;
    public int Add(int x, int y) => Offset + x + y;
    public static string Format(int value) => value.ToString();
    public static string Format(long value) => value.ToString();
    public static string Format(string value) => value;
    public static string Describe(object value) => value.ToString()!;
    public static string Prefer(object value) => "object";
    public static string Prefer(string value) => "string";
    public static void Adjust(ref int value, out int previous) => previous = value++;
    public static void Adjust(int value, out int previous) => previous = value;
    public static int Twice(int value) => value * 2;
}
