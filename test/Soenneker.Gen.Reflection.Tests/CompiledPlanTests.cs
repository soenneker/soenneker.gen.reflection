using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using AwesomeAssertions;

namespace Soenneker.Gen.Reflection.Tests;

public class CompiledPlanTests
{
    [Test]
    public void Open_overloads_distinguish_nested_generic_parameter_positions_and_fixed_types()
    {
        var model = new GenericDescriptorModel();
        _ = GeneratedPlans.GetPlan<GenericDescriptorModel>();
        Func<Dictionary<string, int[]>, int> first = model.Map<int, string>;
        Func<Dictionary<string, string[]>, int> second = model.Map<int, string>;
        Func<List<string>, int> list = model.Map<int, string>;
        Func<int, int> number = model.Map<int, string>;
        Func<long, int> wide = model.Map<int, string>;
        GeneratedCall Bind(Delegate selected) =>
            GeneratedReflection.ResolveGenericCall(selected.Method.GetGenericMethodDefinition(), typeof(int), typeof(string))!;
        Bind(first).Invoke(model, new Dictionary<string, int[]>()).Should().Be(3);
        Bind(second).Invoke(model, new Dictionary<string, string[]>()).Should().Be(4);
        Bind(list).Invoke(model, new List<string>()).Should().Be(5);
        Bind(number).Invoke(model, 1).Should().Be(6);
        Bind(wide).Invoke(model, 1L).Should().Be(7);
        GeneratedReflection.ResolveGenericCall(second.Method.GetGenericMethodDefinition(), typeof(int), typeof(int)).Should().BeNull();
    }

    [Test]
    public void Partial_generic_overloads_distinguish_parameter_types_and_reject_collapsed_signatures()
    {
        var model = new GenericDescriptorModel();
        var plan = GeneratedPlans.GetPlan<GenericDescriptorModel>()!;
        Func<List<string[]>, int> nested = model.Nested<string>;
        GeneratedReflection.ResolveGenericCall(nested.Method.GetGenericMethodDefinition(), typeof(string))!.Invoke(model, new List<string[]>()).Should().Be(1);
        plan.ResolveCall(nested.Method)!.Invoke(model, new List<string[]>()).Should().Be(1);
        Func<string, int> distinct = model.Choose<string>;
        plan.ResolveCall(distinct.Method)!.Invoke(model, "sample").Should().Be(10);
        Func<int, int> collapsed = model.Choose<int>;
        GeneratedReflection.ResolveGenericCall(collapsed.Method.GetGenericMethodDefinition(), typeof(int)).Should().BeNull();
        GeneratedReflection.ResolveGenericCall(collapsed.Method.GetGenericMethodDefinition(), typeof(string)).Should().BeNull();
        GeneratedReflection.ResolveGenericCall(distinct.Method.GetGenericMethodDefinition(), typeof(string))!.Invoke(model, "sample").Should().Be(10);
        plan.ResolveCall(collapsed.Method).Should().BeNull();
        var unseen = collapsed.Method.GetGenericMethodDefinition().MakeGenericMethod(typeof(string));
        plan.ResolveCall(unseen).Should().BeNull();
    }

    [Test]
    public void Runtime_generic_overloads_bind_distinct_observed_signatures()
    {
        var model = new GenericDescriptorModel();
        var plan = GeneratedPlans.GetPlan<GenericDescriptorModel>()!;
        Func<int, int> one = model.Read<int, string>;
        Func<int, string, int> two = model.Read<int, string>;
        GeneratedReflection.ResolveGenericCall(one.Method.GetGenericMethodDefinition(), typeof(int), typeof(string))!.Invoke(model, 3).Should().Be(1);
        GeneratedReflection.ResolveGenericCall(two.Method.GetGenericMethodDefinition(), typeof(int), typeof(string))!.Invoke(model, 3, "two").Should().Be(2);
        GeneratedReflection.ResolveGenericCall(two.Method.GetGenericMethodDefinition(), typeof(int), typeof(long)).Should().BeNull();
        GeneratedReflection.ResolveGenericCall(two.Method, typeof(int), typeof(string)).Should().BeNull();
        plan.ResolveCall(one.Method)!.Invoke(model, 3).Should().Be(1);
        plan.ResolveCall(two.Method)!.Invoke(model, 3, "two").Should().Be(2);
        Func<int, int> partial = model.Read<int, long>;
        plan.ResolveCall(partial.Method)!.Invoke(model, 3).Should().Be(1);
        var unseen = two.Method.GetGenericMethodDefinition().MakeGenericMethod(typeof(int), typeof(long));
        plan.ResolveCall(unseen).Should().BeNull();
    }

    [Test]
    public void Runtime_generic_method_binding_requires_the_observed_closed_arguments()
    {
        var plan = GeneratedPlans.GetPlan<HiddenModel>()!;
        var model = (HiddenModel)plan.NonPublic.GetConstructor(typeof(int))!.Invoke(null, 0)!;
        Func<string, string> group = model.Echo<string>;
        var bound = GeneratedReflection.ResolveCall(group.Method);
        bound.Should().BeSameAs(plan.GetGenericMethod("Echo", [typeof(string)], typeof(string)));
        bound!.Invoke(model, "observed").Should().Be("observed");
        var definition = group.Method.GetGenericMethodDefinition();
        GeneratedReflection.ResolveCall(definition).Should().BeNull();
        GeneratedReflection.ResolveCall(definition.MakeGenericMethod(typeof(decimal))).Should().BeNull();
        GeneratedReflection.ResolveCall(definition.MakeGenericMethod(typeof(List<>))).Should().BeNull();
    }

    [Test]
    public void Nonpublic_descriptor_binding_is_explicit_and_requires_complete_groups()
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var plan = GeneratedReflection.GetPlan<HiddenModel>()!;
        var ctor = typeof(HiddenModel).GetConstructor(hidden, null, [typeof(int)], null)!;
        var increment = typeof(HiddenModel).GetMethod("Increment", hidden, null, [typeof(int)], null)!;
        plan.ResolveCall(ctor).Should().BeNull();
        GeneratedReflection.ResolveCall(increment).Should().BeNull();
        var model = (HiddenModel)GeneratedReflection.ResolveCall(ctor, includeNonPublic: true)!.Invoke(null, 4)!;
        plan.ResolveCall(increment, includeNonPublic: true)!.Invoke(model, 3).Should().Be(7);
        var other = typeof(HiddenModel).GetMethod("Increment", hidden, null, [typeof(string)], null)!;
        plan.ResolveCall(other, true)!.Invoke(model, "ab").Should().Be(9);
        var unsupportedGroup = typeof(HiddenModel).GetMethod("WithRef", hidden, null, [typeof(int)], null)!;
        plan.ResolveCall(unsupportedGroup, true).Should().BeNull();
    }

    [Test]
    public void Runtime_descriptors_bind_the_selected_overload_and_declaring_type()
    {
        var plan = GeneratedReflection.GetPlan<InvokeConstructorModel>()!;
        var ctor = typeof(InvokeConstructorModel).GetConstructor([typeof(string)])!;
        var bound = GeneratedReflection.ResolveCall(ctor);
        bound.Should().BeSameAs(plan.GetConstructor(typeof(string)));
        ((InvokeConstructorModel)bound!.Invoke(null, "bound")!).Text.Should().Be("bound");
        var model = GeneratedReflection.GetPlan<HiddenModel>()!;
        var method = typeof(HiddenModel).GetMethod("Echo", [typeof(string)])!;
        model.ResolveCall(method).Should().BeSameAs(model.GetMethod("Echo", typeof(string)));
        plan.ResolveCall(method).Should().BeNull();
        var hidden = typeof(InvokeConstructorModel).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null, [typeof(long)], null)!;
        GeneratedReflection.ResolveCall(hidden).Should().BeNull();
        GeneratedReflection.ResolveCall(typeof(object).GetMethod(nameof(ToString))!).Should().BeNull();
    }

    [Test]
    public void Wide_positional_invocation_preserves_order_receiver_and_count()
    {
        var plan = GeneratedPlans.GetPlan<HiddenModel>()!;
        Type number = typeof(int);
        var ctor = plan.GetConstructor(number, number, number, number, number)!;
        var model = (HiddenModel)ctor.Invoke(null, 1, 2, 3, 4, 5)!;
        model.Value.Should().Be(54321);
        var assign = plan.NonPublic.GetMethod("AssignEight", number, number, number, number, number, number, number, number)!;
        assign.Invoke(model, 1, 2, 3, 4, 5, 6, 7, 8).Should().BeNull();
        model.Value.Should().Be(87654321);
        Action tooFew = () => assign.Invoke(model, 1, 2, 3, 4, 5, 6, 7);
        tooFew.Should().ThrowExactly<TargetParameterCountException>();
    }

    [Test]
    public void Generic_construction_matches_registered_closed_types_and_clr_argument_order()
    {
        _ = GeneratedPlans.GetPlan<Dictionary<string, int>.KeyCollection>();
        _ = GeneratedPlans.GetPlan<int?>();
        GeneratedPlans.GetClosedType(typeof(Dictionary<,>.KeyCollection), typeof(string), typeof(int))
            .Should().Be(typeof(Dictionary<string, int>.KeyCollection));
        GeneratedPlans.GetClosedType(typeof(Nullable<>), typeof(int)).Should().Be(typeof(int?));
        GeneratedPlans.GetClosedType(typeof(Dictionary<,>.KeyCollection), typeof(int), typeof(string)).Should().BeNull();
        GeneratedPlans.GetClosedType(typeof(Nullable<>)).Should().BeNull();
    }

    [Test]
    public void Compiled_type_tests_and_array_creation_match_runtime_type_operations()
    {
        var plan = GeneratedPlans.GetPlan<int?>()!;
        foreach (object? value in new object?[] { 42, null, 42L })
            plan.IsInstanceOfType(value).Should().Be(typeof(int?).IsInstanceOfType(value));
        plan.CreateArray(3).Should().BeOfType<int?[]>().Which.Length.Should().Be(3);
        Action negative = () => plan.CreateArray(-1);
        negative.Should().Throw<ArgumentOutOfRangeException>();
        GeneratedPlans.GetPlan<int[,]>()!.CreateArray(2).GetType().Should().Be(typeof(int[,]).MakeArrayType());
        GeneratedPlans.GetPlan<IEnumerable<object>>()!.IsInstanceOfType(new List<string>()).Should().BeTrue();
    }

    [Test]
    public void Delegate_plan_invokes_multicast_and_copies_back_byref_arguments()
    {
        var call = GeneratedPlans.GetPlan<RefCallback>()!.DelegateInvoke!;
        call.Should().BeSameAs(GeneratedPlans.GetPlan<RefCallback>()!.GetMethod("Invoke", typeof(int).MakeByRefType()));
        RefCallback callback = (ref int n) => ++n;
        callback += (ref int n) => n *= 3;
        object?[] arguments = { 4 };
        call.Invoke(callback, arguments).Should().Be(15);
        arguments[0].Should().Be(15);

        Func<int, int> increment = n => n + 1;
        var typed = GeneratedPlans.GetPlan<Func<int, int>>()!.DelegateInvoke!.GetDelegate<Func<Func<int, int>, int, int>>()!;
        typed(increment, 4).Should().Be(5);
    }

    [Test]
    public void Nonpublic_generic_owner_preserves_constraints_and_closed_field_types()
    {
        var hidden = GeneratedPlans.GetPlan<GenericPrivateModel<long>>()!.NonPublic;
        var model = hidden.GetConstructor(typeof(long))!.Invoke(null, 9L);
        hidden.GetMethod("Swap", typeof(long))!.Invoke(model, 12L).Should().Be(9L);
        hidden.GetMember("_value", MemberTypes.Field)!.Getter!(model).Should().Be(12L);
        hidden.GetMember("Last", MemberTypes.Property)!.Getter!(null).Should().Be(9L);
    }
    [Test]
    public void Catalog_discovers_concrete_source_types_and_emits_their_plans()
    {
        var catalog = GeneratedPlans.GetImplementations<IComparable<CatalogExample>>();
        catalog.Should().Equal(typeof(CatalogExample));
        var plan = GeneratedPlans.GetPlan(catalog[0]);
        plan!.GetConstructor()!.Invoke(null).Should().BeOfType<CatalogExample>();
        GeneratedPlans.GetImplementations(typeof(IComparable<>)).Should().Contain(typeof(CatalogExample));
        Type missing = typeof(IDisposable);
        GeneratedPlans.GetImplementations(missing).Should().BeEmpty();
    }

    [Test]
    public void Attribute_factories_create_fresh_instances_and_expose_parameter_and_return_metadata()
    {
        var method = GeneratedPlans.GetPlan<HiddenModel>()!.GetMethod("Echo", typeof(string))!;
        method.IsDefined<PlanMarkerAttribute>().Should().BeTrue();
        var first = method.GetCustomAttribute<PlanMarkerAttribute>()!;
        first.Day.Should().Be(DayOfWeek.Saturday);
        first.Values[0] = 99;
        method.GetCustomAttribute<PlanMarkerAttribute>()!.Values.Should().Equal(1);
        ((PlanMarkerAttribute)method.ReturnAttributes.Single(a => a.AttributeType == typeof(PlanMarkerAttribute)).CreateInstance()).Values.Should().Equal(2);
        ((PlanMarkerAttribute)method.GetParameterAttributes(0).Single(a => a.AttributeType == typeof(PlanMarkerAttribute)).CreateInstance()).Values.Should().Equal(3);
    }
    [Test]
    public void Shape_matches_runtime_arrays_nullable_and_closed_generics()
    {
        var vector = GeneratedPlans.GetPlan<string[]>()!.Shape!;
        vector.ElementType.Should().Be(typeof(string));
        vector.ArrayRank.Should().Be(1);
        vector.Interfaces.Should().BeEquivalentTo(typeof(string[]).GetInterfaces());
        var matrix = GeneratedPlans.GetPlan(typeof(string[,]))!.Shape!;
        matrix.ArrayRank.Should().Be(2);
        matrix.BaseType.Should().Be(typeof(Array));
        matrix.Interfaces.Should().BeEquivalentTo(typeof(string[,]).GetInterfaces());
        var optional = GeneratedPlans.GetPlan<int?>()!.Shape!;
        optional.NullableUnderlyingType.Should().Be(typeof(int));
        optional.GenericTypeDefinition.Should().Be(typeof(Nullable<>));
        var map = GeneratedPlans.GetPlan<Dictionary<string, int>>()!.Shape!;
        map.GenericTypeDefinition.Should().Be(typeof(Dictionary<,>));
        map.GenericArguments.Should().Equal(typeof(string), typeof(int));
        map.Interfaces.Should().BeEquivalentTo(typeof(Dictionary<string, int>).GetInterfaces());
    }
    [Test]
    public void Private_declarations_use_compiled_accessors()
    {
        var plan = GeneratedPlans.GetPlan<HiddenModel>()!;
        GeneratedReflection.GetPlan(typeof(HiddenModel)).Should().BeSameAs(plan);
        var hidden = plan.NonPublic;
        var model = (HiddenModel)hidden.GetConstructor(typeof(int))!.Invoke(null, 7)!;
        var field = hidden.GetMember("_value", MemberTypes.Field)!;
        field.Getter!(model).Should().Be(7);
        field.Setter!(model, 11);
        hidden.GetMethod("Increment", typeof(int))!.Invoke(model, 2).Should().Be(13);
        hidden.GetMethod("Prefix", typeof(string))!.Invoke(null, "x").Should().Be("private:x");
        hidden.GetMember("Value", MemberTypes.Property)!.Setter!(model, 17);
        model.Value.Should().Be(17);
        var assign = hidden.GetMethod("Assign", typeof(int), typeof(int), typeof(int), typeof(int))!;
        assign.Invoke(model, 1, 2, 3, 4).Should().BeNull();
        model.Value.Should().Be(1234);
        Action wrongArity = () => assign.Invoke(model, 1, 2, 3);
        wrongArity.Should().Throw<TargetParameterCountException>();
        plan.GetMember("Value", MemberTypes.Property)!.Setter.Should().BeNull();
        plan.GetConstructor(typeof(int)).Should().BeNull();
    }

    [Test]
    public void Closed_methods_use_the_observed_specialization_and_exact_signature()
    {
        var plan = GeneratedPlans.GetPlan<HiddenModel>()!;
        var model = (HiddenModel)plan.NonPublic.GetConstructor(typeof(int))!.Invoke(null, 0)!;
        model.Echo(1).Should().Be(1);
        Func<string, string> group = model.Echo<string>;
        var method = plan.GetGenericMethod("Echo", new[] { typeof(string) }, typeof(string))!;
        method.GetDelegate<Func<HiddenModel, string, string>>()!(model, "hello").Should().Be(group("hello"));
        plan.GetMethod("Echo", typeof(string))!.Invoke(model, "hello").Should().Be("hello!");
        plan.GetGenericMethod("Echo", new[] { typeof(int) }, typeof(int))!.Invoke(model, 9).Should().Be(9);
        plan.GetGenericMethod("Echo", new[] { typeof(decimal) }, typeof(decimal)).Should().BeNull();
    }

    [Test]
    public void Enum_tables_preserve_aliases_and_unsigned_order()
    {
        var info = GeneratedReflection.GetEnum<AliasFlags>()!;
        info.IsFlags.Should().BeTrue();
        info.UnderlyingType.Should().Be(typeof(sbyte));
        info.Values.Should().Equal(Enum.GetValues<AliasFlags>());
        info.Names.Should().Equal("First", "FirstAlias", "Second", "All");
        info.TryGetValue("FirstAlias", out var value).Should().BeTrue();
        info.GetName(value).Should().Be("First");
        info.GetName((AliasFlags)3).Should().BeNull();
        info.TryGetValue("first", out _).Should().BeFalse();
    }
}
