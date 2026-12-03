using System;

namespace Soenneker.Gen.Reflection.Tests;

internal sealed class InvokeMemberModel
{
    public long Number;
    public static string? Text { get; set; }
    public void Assign(long value) => Number = value;
    public long Add(int first, long second) => first + second;
    public int Overloaded(int arg) => arg;
    public int Overloaded(string arg) => arg.Length;
    public string Classify(object value) => "object";
    public string Classify(string value) => "string";
    public string Classify(object[] value) => "object[]";
    public string Classify(string[] value) => "string[]";
    public string Classify() => "empty";
    public string Ambiguous(IComparable value) => "comparable";
    public string Ambiguous(IConvertible value) => "convertible";
    public int Fails => throw new InvalidOperationException("getter");
}
