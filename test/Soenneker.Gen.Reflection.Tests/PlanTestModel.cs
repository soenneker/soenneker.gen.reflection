using System;
using System.Collections.Generic;

namespace Soenneker.Gen.Reflection.Tests;

[PlanMarker(typeof(string), 1, 2, Day = DayOfWeek.Friday)]
public sealed class PlanTestModel
{
    public PlanTestModel(int seed) => Count = seed;
    public int Count;
    public static string Label { get; set; } = "";
    public List<PlanChild> Children { get; } = new();
    public event Action? Changed;
    public int Add(int value) => Count += value;
    public string Add(string value) => value + Count;
    public void Update(ref int input, out string output)
    {
        input += Count;
        output = input.ToString();
        Changed?.Invoke();
    }
}
