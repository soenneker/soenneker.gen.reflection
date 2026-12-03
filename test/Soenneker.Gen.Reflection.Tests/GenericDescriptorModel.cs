using System.Collections.Generic;

namespace Soenneker.Gen.Reflection.Tests;

public sealed class GenericDescriptorModel
{
    public int Map<T, U>(Dictionary<string, T[]> values) => 3;
    public int Map<T, U>(Dictionary<string, U[]> values) => 4;
    public int Map<T, U>(List<U> values) => 5;
    public int Map<T, U>(int values) => 6;
    public int Map<T, U>(long values) => 7;
    public int Nested<T>(List<T[]> value) => 1;
    public int Nested<T>(List<int[]> value) => 2;
    public int Choose<T>(T value) => 10;
    public int Choose<T>(int value) => 20;
    public int Read<T, U>(T first) => 1;
    public int Read<T, U>(T first, U second) => 2;
}
