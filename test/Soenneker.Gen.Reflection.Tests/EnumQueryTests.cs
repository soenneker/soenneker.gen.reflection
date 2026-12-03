using System;
using System.Linq;
using System.Linq.Expressions;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class EnumQueryTests
{
    [Test]
    public void Boxing_preserves_underlying_bits_box_identity_and_runtime_validation()
    {
        static object Box<T>(long value) where T : struct, Enum => Enum.ToObject(typeof(T), value);
        Func<Type, object, object> clr = Enum.ToObject;
        Box<EnumQueryAlias>(-4).Should().Be(EnumQueryAlias.Negative);
        var type = typeof(EnumQueryAlias);
        object[] values = { (sbyte)-8, byte.MaxValue, short.MinValue, ushort.MaxValue,
            int.MinValue, uint.MaxValue, long.MinValue, ulong.MaxValue, DayOfWeek.Friday };
        foreach (var value in values)
        {
            var result = Enum.ToObject(type, value);
            result.Should().Be(clr(type, value));
            result.GetType().Should().Be(type);
            ReferenceEquals(result, Enum.ToObject(type, value)).Should().BeFalse();
        }

        object[] results = { Enum.ToObject(type, (sbyte)-8), Enum.ToObject(type, byte.MaxValue),
            Enum.ToObject(type, short.MinValue), Enum.ToObject(type, ushort.MaxValue),
            Enum.ToObject(type, int.MinValue), Enum.ToObject(type, uint.MaxValue),
            Enum.ToObject(type, long.MinValue), checked(Enum.ToObject(typeof(EnumQueryAlias), ulong.MaxValue)) };
        for (int i = 0; i < results.Length; i++)
            results[i].Should().Be(clr(type, values[i]));

        Action badValue = () => Enum.ToObject(typeof(EnumQueryAlias), "invalid");
        Action nullValue = () => Enum.ToObject(type, null!);
        badValue.Should().ThrowExactly<ArgumentException>();
        nullValue.Should().ThrowExactly<ArgumentNullException>();
        type = typeof(string);
        Action badType = () => Enum.ToObject(type, 0);
        badType.Should().ThrowExactly<ArgumentException>();
    }

    [Test]
    public void Runtime_arrays_match_the_CLR_and_preserve_their_element_type_and_mutability()
    {
        foreach (Type type in new[] { typeof(DayOfWeek), typeof(ConsoleColor), typeof(AttributeTargets), typeof(System.IO.FileAccess) })
        {
            Func<string[]> names = type.GetEnumNames;
            Func<Array> values = type.GetEnumValues;
            Func<Array> numbers = type.GetEnumValuesAsUnderlyingType;
            Enum.GetNames(type).Should().Equal(names());
            Enum.GetValues(type).Cast<object>().Should().Equal(values().Cast<object>());
            type.GetEnumValues().GetType().Should().Be(values().GetType());
            type.GetEnumValuesAsUnderlyingType().Cast<object>().Should().Equal(numbers().Cast<object>());
        }
        var returned = Enum.GetNames(typeof(DayOfWeek));
        returned[0] = "changed";
        Enum.GetNames(typeof(DayOfWeek))[0].Should().Be("Sunday");
    }

    [Test]
    public void Object_lookup_preserves_aliases_numeric_conversions_and_invalid_input_exceptions()
    {
        foreach (Type type in new[] { typeof(DayOfWeek), typeof(EnumQueryAlias) })
        {
            Func<object, string?> name = type.GetEnumName;
            Func<object, bool> defined = type.IsEnumDefined;
            foreach (object value in new object[] { 0, -1, 1L, (short)-4, DayOfWeek.Friday, EnumQueryAlias.Negative, "Friday", "friday", new object(), null! })
            {
                Observe(() => type.GetEnumName(value)).Should().Be(Observe(() => name(value)));
                Observe(() => type.IsEnumDefined(value)).Should().Be(Observe(() => defined(value)));
                Observe(() => Enum.GetName(type, value)).Should().Be(Observe(() => OriginalName(type, value)));
                Observe(() => Enum.IsDefined(type, value)).Should().Be(Observe(() => OriginalDefined(type, value)));
            }
        }
        Expression<Func<string[]>> expression = () => Enum.GetNames(typeof(DayOfWeek));
        ((MethodCallExpression)expression.Body).Method.DeclaringType.Should().Be(typeof(Enum));
    }

    [Test]
    public void Generic_calls_return_typed_arrays_and_accept_unboxed_values()
    {
        Enum.GetValues<EnumQueryAlias>().Should().Equal(EnumQueryAlias.Zero, EnumQueryAlias.None, EnumQueryAlias.Negative);
        Enum.GetValuesAsUnderlyingType<EnumQueryAlias>().Should().BeOfType<short[]>();
        Enum.IsDefined(EnumQueryAlias.Negative).Should().BeTrue();
        Enum.IsDefined((EnumQueryAlias)42).Should().BeFalse();
        Enum.GetName(DayOfWeek.Friday).Should().Be("Friday");
        Enum.GetNames<DayOfWeek>()[6].Should().Be("Saturday");
    }

    [Test]
    public void Open_generic_calls_support_observed_and_external_specializations()
    {
        Check(DayOfWeek.Friday);
        Check(StringSplitOptions.RemoveEmptyEntries);
        static void Check<T>(T value) where T : struct, Enum
        {
            Func<T[]> originalValues = Enum.GetValues<T>;
            Func<T, string?> originalName = Enum.GetName<T>;
            Func<T, bool> originalDefined = Enum.IsDefined<T>;
            Enum.GetValues<T>().Should().Equal(originalValues());
            Enum.GetName(value).Should().Be(originalName(value));
            Enum.IsDefined(value).Should().Be(originalDefined(value));
        }
    }

    [Test]
    public void Custom_type_receivers_and_nulls_keep_virtual_call_behavior()
    {
        Type? type = new EnumQueryType(typeof(DayOfWeek));
        type.GetEnumNames().Should().Equal("custom");
        type = null;
        (type?.GetEnumNames()).Should().BeNull();
        Action nullCall = () => type!.GetEnumNames();
        nullCall.Should().ThrowExactly<NullReferenceException>();
        Enum.IsDefined(value: "Friday", enumType: typeof(DayOfWeek)).Should().BeTrue();
    }

    private static readonly Func<Type, object, string?> OriginalName = Enum.GetName;
    private static readonly Func<Type, object, bool> OriginalDefined = Enum.IsDefined;

    private static object? Observe(Func<object?> operation)
    {
        try { return operation(); }
        catch (ArgumentException e) { return (e.GetType(), e.ParamName); }
        catch (Exception e) { return e.GetType(); }
    }
}
