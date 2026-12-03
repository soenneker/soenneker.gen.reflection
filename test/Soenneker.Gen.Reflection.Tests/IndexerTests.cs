using System;
using System.Collections.Generic;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class IndexerTests
{
    [Test]
    public void Binds_instance_and_static_property_methods()
    {
        var plan = GeneratedReflection.GetPlan<PropertyAccessProbe>()!;
        var number = typeof(PropertyAccessProbe).GetProperty(nameof(PropertyAccessProbe.Number))!;
        var model = new PropertyAccessProbe();
        plan.ResolveCall(number.SetMethod!)!.Invoke(model, 37);
        plan.ResolveCall(number.GetMethod!)!.Invoke(model).Should().Be(37);
        var text = typeof(PropertyAccessProbe).GetProperty(nameof(PropertyAccessProbe.Text))!;
        var getter = plan.ResolveCall(text.GetMethod!)!.GetDelegate<Func<string?>>()!;
        getter().Should().Be(PropertyAccessProbe.Text);
    }

    [Test]
    public void Write_only_indexer_updates_a_boxed_struct()
    {
        var plan = GeneratedReflection.GetPlan<IndexedStruct>()!;
        var item = plan.GetIndexer("Item", typeof(int))!;
        item.Getter.Should().BeNull();
        item.ParameterTypes.Should().Equal(typeof(int));
        item.ValueType.Should().Be(typeof(int));
        object boxed = new IndexedStruct();
        item.Setter!.Invoke(boxed, 3, 9);
        ((IndexedStruct)boxed).Value.Should().Be(12);
    }
    [Test]
    public void Resolves_overloads_by_metadata_name_and_signature()
    {
        var plan = GeneratedReflection.GetPlan<IndexerTestModel>()!;
        plan.Indexers.Count.Should().Be(2);
        plan.GetIndexer("Item", typeof(string)).Should().BeNull();
        plan.GetIndexer("Cell", typeof(int)).Should().BeNull();
        plan.HasCompleteInstanceAccessors.Should().BeFalse();
        var model = new IndexerTestModel();
        var cell = plan.GetIndexer("Cell", typeof(int), typeof(int))!;
        var descriptor = typeof(IndexerTestModel).GetProperty("Cell", new[] { typeof(int), typeof(int) })!;
        plan.ResolveCall(descriptor.GetMethod!).Should().BeSameAs(cell.Getter);
        plan.ResolveCall(descriptor.SetMethod!).Should().BeSameAs(cell.Setter);
        cell.Setter!.Invoke(model, 2, 3, 19);
        cell.Getter!.Invoke(model, 2, 3).Should().Be(19);
        typeof(IndexerTestModel).GetProperty("Cell", new[] { typeof(int), typeof(int) })!.GetValue(model, new object[] { 2, 3 }).Should().Be(19);
        var text = plan.GetIndexer("Cell", typeof(string))!;
        text.Setter.Should().BeNull();
        text.Getter!.GetDelegate<Func<IndexerTestModel, string, string>>()!(model, "v").Should().Be("v14");
        Action invalid = () => cell.Setter.Invoke(model, 1);
        invalid.Should().Throw<TargetParameterCountException>();
    }

    [Test]
    public void Compiles_typed_access_to_an_external_generic_indexer()
    {
        var plan = GeneratedReflection.GetPlan<Dictionary<string, int>>()!;
        var item = plan.GetIndexer("Item", typeof(string))!;
        var set = item.Setter!.GetDelegate<Action<Dictionary<string, int>, string, int>>()!;
        var get = item.Getter!.GetDelegate<Func<Dictionary<string, int>, string, int>>()!;
        var dictionary = new Dictionary<string, int>();
        set(dictionary, "k", 42);
        get(dictionary, "k").Should().Be(42);
        Action missing = () => get(dictionary, "missing");
        missing.Should().Throw<KeyNotFoundException>();
    }
}
