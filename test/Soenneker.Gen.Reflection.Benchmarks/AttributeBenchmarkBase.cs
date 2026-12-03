[BenchmarkMarker]
[System.ComponentModel.Description("inherited")]
public class AttributeBenchmarkBase
{
    [BenchmarkMarker]
    public AttributeBenchmarkBase() { }

    [BenchmarkMarker]
    public virtual int Count => 1;

    [return: BenchmarkMarker]
    public int Read(int value) => value;
    public string Read(string value) => value;
}
