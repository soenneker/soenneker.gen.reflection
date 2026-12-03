using System;
using System.Collections.Generic;
using System.Reflection;
using AwesomeAssertions;
using Soenneker.Gen.Reflection.Tests.Types;

namespace Soenneker.Gen.Reflection.Tests;

public class ReferencedMemberQueryTests
{
    [Test]
    public void Referenced_struct_fields_and_methods_operate_on_the_selected_box()
    {
        object box = new ValueTuple<int, int>(2, 3);
        var first = typeof(ValueTuple<int, int>).GetField("Item1")!;
        first.SetValue(box, 7);
        first.GetValue(box).Should().Be(7);
        ((ValueTuple<int, int>)box).Item1.Should().Be(7);
        var builder = new System.Text.StringBuilder();
        var append = typeof(System.Text.StringBuilder).GetMethod("Append", [typeof(string)])!;
        append.Invoke(builder, ["hello"]).Should().BeSameAs(builder);
        builder.ToString().Should().Be("hello");
    }

    [Test]
    public void Creates_and_populates_a_model_from_a_referenced_project()
    {
        var ctor = typeof(ExternalProjectDto).GetConstructor(Type.EmptyTypes)!;
        var model = (ExternalProjectDto)ctor.Invoke(null);
        var id = model.GetType().GetProperty(nameof(ExternalProjectDto.Id))!;
        id.SetValue(model, "generated");
        model.Id.Should().Be("generated");
        id.GetValue(model).Should().Be("generated");
        Action wrongTarget = () => id.GetValue(new object());
        wrongTarget.Should().ThrowExactly<TargetException>();
    }

    [Test]
    public void Framework_constructor_and_indexer_honor_binder_conversions_and_exception_wrapping()
    {
        var ctor = typeof(List<string>).GetConstructor([typeof(int)])!;
        var list = (List<string>)ctor.Invoke([(short)3]);
        list.Capacity.Should().Be(3);
        list.Add("first");
        var item = typeof(List<string>).GetProperty("Item", [typeof(int)])!;
        item.SetValue(list, "second", [0]);
        item.GetValue(list, [(short)0]).Should().Be("second");
        Action outside = () => item.GetValue(list, [1]);
        outside.Should().ThrowExactly<TargetInvocationException>().WithInnerException<ArgumentOutOfRangeException>();
    }
}
