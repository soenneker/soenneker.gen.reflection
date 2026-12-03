using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class StaticTypeQueryTests
{
    [Test]
    public void Source_property_queries_preserve_getter_effects_and_reassignment()
    {
        var source = new QueryTypeSource<int>();
        source.Element.GetElementType().Should().Be(typeof(int));
        source.Reads.Should().Be(1);
        Nullable.GetUnderlyingType(source.Selected).Should().Be(typeof(int));
        source.Selected = typeof(decimal?);
        Nullable.GetUnderlyingType(source.Selected).Should().Be(typeof(decimal));
    }

    [Test]
    public void Inferred_static_queries_preserve_fallback_for_reassigned_types_and_null()
    {
        static Type? Underlying(Type input, bool known)
        {
            Type selected = known ? typeof(long?) : input;
            return Nullable.GetUnderlyingType(selected);
        }
        static Type EnumUnderlying(Type input, bool known)
        {
            Type selected = known ? typeof(DayOfWeek) : input;
            return Enum.GetUnderlyingType(selected);
        }
        static TypeCode Code(Type? input, bool known)
        {
            Type? selected = known ? typeof(decimal) : input;
            return Type.GetTypeCode(selected);
        }
        Underlying(typeof(int), true).Should().Be(typeof(long));
        Underlying(typeof(int?), false).Should().Be(typeof(int));
        var delegated = new TypeDelegator(typeof(long?));
        Func<Type, Type?> original = Nullable.GetUnderlyingType;
        Underlying(delegated, false).Should().Be(original(delegated));
        EnumUnderlying(typeof(int), true).Should().Be(typeof(int));
        Action invalid = () => EnumUnderlying(typeof(int), false);
        invalid.Should().ThrowExactly<ArgumentException>();
        Code(null, true).Should().Be(TypeCode.Decimal);
        Code(null, false).Should().Be(TypeCode.Empty);
    }

    [Test]
    public void Constant_queries_preserve_CLR_results()
    {
        Type.GetTypeCode(typeof(DayOfWeek)).Should().Be(TypeCode.Int32);
        Type.GetTypeCode(typeof(int?)).Should().Be(TypeCode.Object);
        Type.GetTypeCode(typeof(DBNull)).Should().Be(TypeCode.DBNull);
        Type.GetTypeCode(typeof(DateTime)).Should().Be(TypeCode.DateTime);
        Nullable.GetUnderlyingType(typeof(int?)).Should().Be(typeof(int));
        Nullable.GetUnderlyingType(typeof(Nullable<>)).Should().BeNull();
        Nullable.GetUnderlyingType(typeof(List<>)).Should().BeNull();
        Enum.GetUnderlyingType(typeof(DayOfWeek)).Should().Be(typeof(int));
        Action invalid = () => Enum.GetUnderlyingType(typeof(int));
        invalid.Should().ThrowExactly<ArgumentException>();
        Expression<Func<Type?>> tree = () => Nullable.GetUnderlyingType(typeof(int?));
        ((MethodCallExpression)tree.Body).Method.DeclaringType.Should().Be(typeof(Nullable));
    }

    [Test]
    public void Runtime_and_generic_inputs_match_the_original_method()
    {
        static Type? Underlying<T>() => Nullable.GetUnderlyingType(typeof(T));
        Underlying<int?>().Should().Be(typeof(int));
        Underlying<string>().Should().BeNull();
        static Type EnumUnderlying<T>() where T : struct, Enum => Enum.GetUnderlyingType(typeof(T));
        EnumUnderlying<DayOfWeek>().Should().Be(typeof(int));
        Func<Type, Type> enumOriginal = Enum.GetUnderlyingType;
        foreach (var type in new[] { typeof(DayOfWeek), typeof(TypeCode), new TypeDelegator(typeof(DayOfWeek)) })
        {
            Enum.GetUnderlyingType(type).Should().Be(enumOriginal(type));
            Func<Type> instanceOriginal = type.GetEnumUnderlyingType;
            type.GetEnumUnderlyingType().Should().Be(instanceOriginal());
        }
        Func<Type, Type?> original = Nullable.GetUnderlyingType;
        foreach (var type in new[] { typeof(long?), typeof(int?), typeof(Enum), typeof(int), new TypeDelegator(typeof(int?)) })
            Nullable.GetUnderlyingType(type).Should().Be(original(type));
        Action invalid = () => Nullable.GetUnderlyingType(null!);
        invalid.Should().ThrowExactly<ArgumentNullException>();
    }
}
