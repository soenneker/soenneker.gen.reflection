using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class TypeQueryTests
{
    [Test]
    public void Interface_name_presence_distinguishes_known_and_incomplete_hierarchies()
    {
        var list = GeneratedReflection.GetPlan<List<int>>()!;
        list.ImplementsInterfaceNamed("ICollection`1").Should().BeTrue();
        list.ImplementsInterfaceNamed("DefinitelyMissing").Should().BeNull();
        list.ImplementsInterface(typeof(ICollection<int>)).Should().BeTrue();
        list.ImplementsInterface(typeof(ICollection<string>)).Should().BeNull();
        var model = GeneratedReflection.GetPlan<HiddenModel>()!;
        model.ImplementsInterface(typeof(IDisposable)).Should().BeFalse();
        model.ImplementsInterfaceNamed("ICollection`1").Should().BeFalse();
    }

    [Test]
    public void Inferred_base_and_interface_queries_use_the_runtime_identity()
    {
        Type declared = typeof(InvalidOperationException);
        Type parent = declared.BaseType!;
        parent.IsInstanceOfType(new FormatException()).Should().BeTrue();

        Type owner = typeof(IReadOnlyList<int>);
        foreach (Type contract in owner.GetInterfaces())
            contract.IsInstanceOfType(new List<int>()).Should().BeTrue();
    }

    [Test]
    public void Type_queries_feed_specializations_through_nested_runtime_results()
    {
        Type owner = typeof(Dictionary<string[], DayOfWeek>);
        Type[] arguments = owner.GetGenericArguments();
        var argument = arguments[0];
        Type element = argument.GetElementType()!;
        element.MakeArrayType(2).Should().Be(typeof(string[,]));
        arguments[1].GetEnumUnderlyingType().Should().Be(typeof(int));

        arguments[0] = typeof(long[]);
        element = arguments[0].GetElementType()!;
        element.MakeArrayType(2).Should().Be(typeof(long[,]));
    }

    [Test]
    public void Inferred_array_construction_preserves_rank_and_receiver_dispatch()
    {
        Type element = typeof(int);
        element.MakeArrayType().Should().Be(typeof(int[]));
        element = typeof(string[]);
        element.MakeArrayType(2).Should().Be(typeof(string[,][]));
        element.MakeArrayType(1).IsSZArray.Should().BeFalse();
        element = null!;
        Action missing = () => element.MakeArrayType();
        missing.Should().ThrowExactly<NullReferenceException>();
    }

    [Test]
    public void Inferred_shape_queries_dispatch_on_the_actual_runtime_type()
    {
        Type[] arrays = [typeof(int[]), typeof(string[,]), new TypeDelegator(typeof(long[,,]))];
        for (var i = 0; i < arrays.Length; i++)
        {
            var array = arrays[i];
            array.GetArrayRank().Should().Be(i + 1);
            array.GetElementType().Should().Be(new[] { typeof(int), typeof(string), typeof(long) }[i]);
        }

        Type type = typeof(Dictionary<int, string>);
        type.GetGenericTypeDefinition().Should().Be(typeof(Dictionary<,>));
        type.GetGenericArguments().Should().Equal(typeof(int), typeof(string));
        type = typeof(DayOfWeek);
        type.GetEnumUnderlyingType().Should().Be(typeof(int));
        type.IsInstanceOfType(DayOfWeek.Friday).Should().BeTrue();
        Action invalid = () => type.GetArrayRank();
        invalid.Should().ThrowExactly<ArgumentException>();

        type = null!;
        Action missing = () => type.GetGenericArguments();
        missing.Should().ThrowExactly<NullReferenceException>();
    }

    [Test]
    public void Generic_arguments_use_CLR_order_and_each_nonempty_result_is_writable()
    {
        var first = typeof(Dictionary<string, long>.KeyCollection).GetGenericArguments();
        first.Should().Equal(typeof(string), typeof(long));
        first[0] = typeof(void);
        typeof(Dictionary<string, long>.KeyCollection).GetGenericArguments().Should().Equal(typeof(string), typeof(long));
        typeof(Dictionary<string, long>.KeyCollection).GetGenericTypeDefinition().Should().Be(typeof(Dictionary<,>.KeyCollection));
        typeof(string[]).GetGenericArguments().Should().BeEmpty();
    }

    [Test]
    public void Shape_queries_preserve_array_enum_and_instance_semantics()
    {
        typeof(int[][,]).GetElementType().Should().Be(typeof(int[,]));
        typeof(int[,]).MakeArrayType().Should().Be(typeof(int[][,]));
        typeof(int[]).MakeArrayType(2).Should().Be(typeof(int[,][]));
        typeof(int).MakeArrayType(1).IsSZArray.Should().BeFalse();
        typeof(int[,,]).GetArrayRank().Should().Be(3);
        typeof(int).GetElementType().Should().BeNull();
        typeof(DayOfWeek).GetEnumUnderlyingType().Should().Be(typeof(int));
        typeof(int?).IsInstanceOfType(5).Should().BeTrue();
        typeof(int?).IsInstanceOfType(null).Should().BeFalse();
        typeof(IEnumerable<object>).IsInstanceOfType(new List<string>()).Should().BeTrue();
        Action invalid = () => typeof(int).GetArrayRank();
        invalid.Should().ThrowExactly<ArgumentException>();
        Expression<Func<Type[]>> expression = () => typeof(List<int>).GetGenericArguments();
        ((MethodCallExpression)expression.Body).Method.DeclaringType.Should().Be(typeof(Type));
    }
}
