namespace Soenneker.Gen.Reflection.Tests;

public sealed class HiddenModel
{
    private int _value;
    private HiddenModel(int value) => _value = value;
    public int Value { get => _value; private set => _value = value; }
    private int Increment(int amount) => _value += amount;
    private static string Prefix(string text) => "private:" + text;
    public T Echo<T>(T value) => value;
    [PlanMarker(typeof(int), 1, Day = System.DayOfWeek.Saturday)]
    [return: PlanMarker(typeof(string), 2)]
    public string Echo([PlanMarker(typeof(bool), 3)] string value) => value + "!";
}
