namespace Soenneker.Gen.Reflection.Tests;

public sealed class HiddenModel
{
    private int _value;
    private HiddenModel(int value) => _value = value;
    public int Value { get => _value; private set => _value = value; }
    private int Increment(int amount) => _value += amount;
    private void Assign(int a, int b, int c, int d) => _value = 1000 * a + 100 * b + 10 * c + d;
    public HiddenModel(int a, int b, int c, int d, int e) => _value = a + 10 * b + 100 * c + 1000 * d + 10000 * e;
    private void AssignEight(int a, int b, int c, int d, int e, int f, int g, int h) =>
        _value = a + 10 * b + 100 * c + 1000 * d + 10000 * e + 100000 * f + 1000000 * g + 10000000 * h;
    private int Increment(string text) => _value += text.Length;
    private int WithRef(int value) => value;
    private int WithRef(ref int value) => ++value;
    private static string Prefix(string text) => "private:" + text;
    public T Echo<T>(T value) => value;
    [PlanMarker(typeof(int), 1, Day = System.DayOfWeek.Saturday)]
    [return: PlanMarker(typeof(string), 2)]
    public string Echo([PlanMarker(typeof(bool), 3)] string value) => value + "!";
}
