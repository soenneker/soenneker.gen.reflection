using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class BoxedPropertyQueryTests
{
    [Test]
    public void Accessors_operate_on_the_original_box_and_preserve_binder_conversions()
    {
        object box = new MutablePropertyStruct();
        var value = typeof(MutablePropertyStruct).GetProperty(nameof(MutablePropertyStruct.Value))!;
        value.SetValue(box, 4);
        typeof(MutablePropertyStruct).GetProperty(nameof(MutablePropertyStruct.Next))!.GetValue(box).Should().Be(5);
        ((MutablePropertyStruct)box).Value.Should().Be(5);
        var indexer = typeof(MutablePropertyStruct).GetProperty("Item")!;
        indexer.SetValue(box, 10, [3]);
        indexer.GetValue(box, [2]).Should().Be(9);
        value.SetValue(box, (short)12);
        value.GetValue(box).Should().Be(12);
        var advance = typeof(MutablePropertyStruct).GetMethod(nameof(MutablePropertyStruct.Advance))!;
        advance.Invoke(box, [2]).Should().Be(14);
        ((MutablePropertyStruct)box).Value.Should().Be(14);
        Action invalid = () => value.SetValue("wrong target", 4);
        invalid.Should().Throw<TargetException>();
    }
}
