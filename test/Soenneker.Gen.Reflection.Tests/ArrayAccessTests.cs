using System;
using System.Linq.Expressions;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class ArrayAccessTests
{
    [Test]
    public void Clearing_array_slots_uses_CLR_defaults()
    {
        Array numbers = new int[] { 9 };
        numbers.SetValue(null, 0);
        numbers.GetValue(0).Should().Be(0);
        Array references = new Uri[] { new("https://example.com/") };
        references.SetValue(null, new long[] { 0 });
        references.GetValue(0).Should().BeNull();
        Array matrix = new int?[,] { { 9 } };
        matrix.SetValue(null, 0, 0);
        matrix.GetValue(0, 0).Should().BeNull();
    }

    [Test]
    public void Runtime_element_types_preserve_boxing_covariance_and_CLR_conversions()
    {
        foreach (Array original in new Array[] { new int[2], new uint[2], new DayOfWeek[2], new int?[2], new string[2], new object[2] })
        {
            Array actual = (Array)original.Clone();
            Action<object?, int> clrSet = original.SetValue;
            Func<int, object?> clrGet = original.GetValue;
            foreach (object? value in new object?[] { null, (byte)1, 2, 3u, DayOfWeek.Friday, "text", new object() })
            {
                Error(() => actual.SetValue(value, 1)).Should().Be(Error(() => clrSet(value, 1)));
                actual.GetValue(1).Should().Be(clrGet(1));
                actual.GetValue(1)?.GetType().Should().Be(clrGet(1)?.GetType());
            }
        }
    }

    [Test]
    public void Rank_lower_bounds_and_invalid_indices_match_array_methods()
    {
        Array actual = Array.CreateInstance(typeof(long), [2, 3], [-2, 7]);
        Array original = (Array)actual.Clone();
        _ = typeof(long[,]);
        Action<object?, int[]> clrSet = original.SetValue;
        Func<int[], object?> clrGet = original.GetValue;
        foreach (int[] indices in new int[][] { [-1, 8], [-3, 8], [0], [], null! })
        {
            Error(() => actual.SetValue(19L, indices)).Should().Be(Error(() => clrSet(19L, indices)));
            Error(() => actual.GetValue(indices)).Should().Be(Error(() => clrGet(indices)));
        }
        actual.GetValue(-1, 8).Should().Be(19L);
        actual.SetValue(21L, -1, 8);
        actual.GetValue(new[] { -1, 8 }).Should().Be(21L);
        Array vector = new string[] { "one" };
        vector.GetValue(new[] { 0 }).Should().Be("one");
        Array? absent = null;
        (absent?.GetValue(0)).Should().BeNull();
        Expression<Func<object?>> expression = () => vector.GetValue(0);
        ((MethodCallExpression)expression.Body).Method.DeclaringType.Should().Be(typeof(Array));
    }

    [Test]
    public void Wide_indices_preserve_range_validation_and_exception_order()
    {
        Array array = new int[3, 4];
        Action<object?, long, long> clrSet = array.SetValue;
        Func<long[], object?> clrGet = array.GetValue;
        foreach (long i in new long[] { -1, 1, 3, 1L << 32, long.MinValue })
        {
            Error(() => array.SetValue(17, i, 2L)).Should().Be(Error(() => clrSet(17, i, 2L)));
            long[] indices = [i, 2];
            Error(() => array.GetValue(indices)).Should().Be(Error(() => clrGet(indices)));
        }
        array.GetValue(new long[] { 1, 2 }).Should().Be(17);
    }

    [Test]
    public void Statically_typed_receivers_keep_actual_array_type_checks()
    {
        int[] signed = (int[])(object)new uint[] { 4 };
        signed.GetValue(0).Should().BeOfType<uint>();
        object[] objects = new string[1];
        Action<object?, int> original = objects.SetValue;
        Error(() => objects.SetValue(42, 0)).Should().Be(Error(() => original(42, 0)));
        objects.SetValue("valid", 0);
        objects.GetValue(0).Should().Be("valid");
    }

    private static (Type?, string?) Error(Action action)
    {
        try { action(); return default; }
        catch (Exception e) { return (e.GetType(), (e as ArgumentException)?.ParamName); }
    }
}
