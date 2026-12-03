namespace Soenneker.Gen.Reflection.Tests;

public class PropertySelectionModel : PropertySelectionBase<string>
{
    public new string Value { get; set; } = "derived";
    private new int Hidden => 2;
    public override string Description => "derived";
    public override int Count => 2;
    public string this[string key] => key;
    public int Case => 1;
    public int CASE => 2;
}
