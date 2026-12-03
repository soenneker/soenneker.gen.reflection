using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class PropertyAccessQueryTests
{
    [Test]
    public void Runtime_lookup_respects_the_reflected_type_when_a_derived_property_hides_a_base_property()
    {
        static object? Assign(PropertyAccessProbe target, bool selectBase, object value)
        {
            Type type = selectBase ? typeof(PropertyAccessProbe) : target.GetType();
            var property = type.GetProperty("Number")!;
            property.SetValue(target, value);
            return property.GetValue(target);
        }

        var model = new HiddenPropertyProbe();
        Assign(model, true, 4).Should().Be(4);
        Assign(model, false, (short)7).Should().Be(7);
        model.Number.Should().Be(7);
        ((PropertyAccessProbe)model).Number.Should().Be(4);
    }

    [Test]
    public void Exact_indexer_signatures_select_the_correct_generated_accessor()
    {
        var model = new IndexerTestModel();
        var numeric = typeof(IndexerTestModel).GetProperty("Cell", typeof(int), [typeof(int), typeof(int)])!;
        numeric.SetValue(model, 19, [2, 3]);
        numeric.GetValue(model, [(short)2, 3]).Should().Be(19);
        typeof(IndexerTestModel).GetProperty("Cell", [typeof(string)])!.GetValue(model, ["v"]).Should().Be("v14");
        typeof(IndexerTestModel).GetProperty("Cell", typeof(string))!.GetValue(model, ["w"]).Should().Be("w14");
    }

    [Test]
    public void Indexed_access_checks_each_argument_and_falls_back_for_widening()
    {
        var model = new PropertyAccessProbe();
        object?[] keys = [3, "ab"];
        typeof(PropertyAccessProbe).GetProperty("Item")!.SetValue(model, 20, keys);
        model.Number.Should().Be(15);
        typeof(PropertyAccessProbe).GetProperty("Item")!.GetValue(model, keys).Should().Be(20);
        keys[0] = (short)4;
        typeof(PropertyAccessProbe).GetProperty("Item")!.GetValue(model, keys).Should().Be(21);
        Action invalid = () => typeof(PropertyAccessProbe).GetProperty("Item")!.GetValue(model, [1]);
        invalid.Should().ThrowExactly<TargetParameterCountException>();
    }

    [Test]
    public void Chained_access_preserves_values_binder_conversions_and_index_validation()
    {
        var model = new PropertyAccessProbe();
        typeof(PropertyAccessProbe).GetProperty("Number")!.SetValue(model, 34);
        typeof(PropertyAccessProbe).GetProperty("Number")!.GetValue(model).Should().Be(34);
        typeof(PropertyAccessProbe).GetProperty("Number")!.SetValue(model, (short)7, []);
        model.Number.Should().Be(7);
        typeof(PropertyAccessProbe).GetProperty("Number")!.SetValue(model, null);
        model.Number.Should().Be(0);
        typeof(PropertyAccessProbe).GetProperty("Optional")!.SetValue(model, 12);
        model.Optional.Should().Be(12);
        typeof(PropertyAccessProbe).GetProperty("Optional")!.SetValue(model, null);
        model.Optional.Should().BeNull();
        typeof(PropertyAccessProbe).GetProperty("Text")!.SetValue(new object(), "hello");
        typeof(PropertyAccessProbe).GetProperty("Text")!.GetValue(null, []).Should().Be("hello");
        Action badIndex = () => typeof(PropertyAccessProbe).GetProperty("Number")!.GetValue(model, [0]);
        badIndex.Should().ThrowExactly<TargetParameterCountException>();
    }

    [Test]
    public void Accessor_exceptions_are_wrapped_and_invalid_receivers_use_CLR_validation()
    {
        var model = new PropertyAccessProbe();
        Action get = () => typeof(PropertyAccessProbe).GetProperty("Throws")!.GetValue(model);
        get.Should().ThrowExactly<TargetInvocationException>().WithInnerException<FormatException>();
        Action set = () => typeof(PropertyAccessProbe).GetProperty("Throws")!.SetValue(model, "x");
        set.Should().ThrowExactly<TargetInvocationException>().WithInnerException<InvalidOperationException>();
        Action wrong = () => typeof(PropertyAccessProbe).GetProperty("Number")!.GetValue(new object());
        wrong.Should().ThrowExactly<TargetException>();
    }
}
