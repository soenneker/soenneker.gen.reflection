using System;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class TypePlanTests
{
    [Test]
    public void Runtime_plan_constructs_invokes_overloads_and_binds_members()
    {
        var plan = GeneratedReflection.GetPlan(typeof(PlanTestModel))!;
        var marker = System.Linq.Enumerable.Single(plan.Attributes, a => a.AttributeType == typeof(PlanMarkerAttribute));
        marker.ConstructorArguments[0].Should().Be(typeof(string));
        ((int[])marker.ConstructorArguments[1]!).Should().Equal(1, 2);
        marker.NamedArguments["Day"].Should().Be(DayOfWeek.Friday);
        var ctor = plan.GetConstructor(typeof(int))!;
        ctor.ParameterNames[0].Should().Be("seed");
        var construct = ctor.GetDelegate<Func<int, PlanTestModel>>()!;
        var typed = plan.GetMethod("Add", typeof(int))!.GetDelegate<Func<PlanTestModel, int, int>>()!;
        typed(construct(7), 2).Should().Be(9);
        object model = ctor.Invoke(null, 12)!;
        var add = plan.GetMethod("Add", typeof(int))!;
        add.Invoke(model, 2).Should().Be(14);
        plan.GetMethod("Add", typeof(string))!.Invoke(model, "v").Should().Be("v14");
        plan.GetMember("Count", MemberTypes.Field)!.Getter!(model).Should().Be(14);
        var label = plan.GetMember("Label", MemberTypes.Property)!;
        label.Setter!(null, "test");
        label.Getter!(null).Should().Be("test");
        Action wrongCount = () => add.Invoke(model);
        wrongCount.Should().Throw<TargetParameterCountException>();
    }

    [Test]
    public void Byref_arguments_and_event_subscriptions_work()
    {
        var plan = GeneratedReflection.GetPlan<PlanTestModel>()!;
        var model = new PlanTestModel(5);
        int calls = 0;
        Action handler = () => calls++;
        var changed = plan.Events[0];
        changed.Add(model, handler);
        var update = plan.GetMethod("Update", typeof(int).MakeByRefType(), typeof(string).MakeByRefType())!;
        object?[] args = { 4, null };
        update.Invoke(model, args);
        args[0].Should().Be(9);
        args[1].Should().Be("9");
        changed.Remove(model, handler);
        update.Invoke(model, args);
        calls.Should().Be(1);
    }

    [Test]
    public void Nested_collection_element_is_discovered_and_boxed_struct_mutations_persist()
    {
        Func<Type, GeneratedTypePlan?> findRegistered = GeneratedReflection.GetPlan;
        Type runtimeType = typeof(PlanChild);
        var plan = findRegistered(runtimeType)!;
        object boxed = new PlanChild();
        plan.GetMember("Value", MemberTypes.Field)!.Setter!(boxed, 8);
        plan.GetMethod("Increment")!.Invoke(boxed);
        ((PlanChild)boxed).Value.Should().Be(9);
        Type unknown = typeof(Random);
        findRegistered(unknown).Should().BeNull();
    }
}
