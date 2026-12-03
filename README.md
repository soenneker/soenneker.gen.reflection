[![](https://img.shields.io/nuget/v/soenneker.gen.reflection.svg?style=for-the-badge)](https://www.nuget.org/packages/soenneker.gen.reflection/)
[![](https://img.shields.io/github/actions/workflow/status/soenneker/soenneker.gen.reflection/publish-package.yml?style=for-the-badge)](https://github.com/soenneker/soenneker.gen.reflection/actions/workflows/publish-package.yml)
[![](https://img.shields.io/nuget/dt/soenneker.gen.reflection.svg?style=for-the-badge)](https://www.nuget.org/packages/soenneker.gen.reflection/)
[![](https://img.shields.io/github/actions/workflow/status/soenneker/soenneker.gen.reflection/codeql.yml?label=CodeQL&style=for-the-badge)](https://github.com/soenneker/soenneker.gen.reflection/actions/workflows/codeql.yml)

# Soenneker.Gen.Reflection

A C# source generator for named member access and lightweight type metadata.

## Install

Add the package directly to each project containing generated reflection calls:

```bash
dotnet add package Soenneker.Gen.Reflection
```

Source generators do not flow transitively through ordinary project references.

## Accessors for reflection-based libraries

A library that receives a runtime `PropertyInfo` or `FieldInfo` can reference this package and call `GeneratedMemberAccessors.Resolve(member)` once while binding its model. The returned getter and setter use ordinary object-based delegates. Either can be null. The library can use its existing accessor for each missing delegate.

Mark a model type parameter with `[GenerateMemberAccessors]` on the library API, including its interface declaration when callers use an interface. For example, `Generate<[GenerateMemberAccessors] T>()` allows the registration generator in the consuming project to discover `Generate<Customer>()`. Callers can also register a specific closed type using `[assembly: GenerateMemberAccessors(typeof(Customer))]`. The registration generator flows through the package’s buildTransitive assets.

Registration covers public instance fields and non-indexed properties on the selected class and its base classes. Read-only and init-only members receive getters when available. Public fields and properties on source models also discover nested source types, including array and generic collection elements. Register external nested types explicitly. Registration supplies delegates for member access. The library still owns discovery, construction, and fallback for runtime-only types.
## Compiled type plans

```csharp
var plan = GeneratedReflection.GetPlan<Customer>()!;
var constructor = plan.GetConstructor(typeof(string))!;
object customer = constructor.Invoke(null, "Ada")!;
var name = plan.GetMember("Name", System.Reflection.MemberTypes.Property);
object? value = name?.Getter?.Invoke(customer);
var update = plan.GetMethod("UpdateAddress", typeof(string));
update?.Invoke(customer, "Main Street");
```

`GetPlan<T>()` and `GetPlan(typeof(Customer))` request generation. A variable of type `Type` retrieves an existing registration or returns null. Registration is per closed type. The plan is materialized once on first use. Capture a constructor, method or accessor when repeatedly operating on the same member. For supported signatures, `GetDelegate<Func<Customer, int, int>>()` returns a typed open delegate that takes the customer and an integer argument, avoiding an argument array and boxing. By-reference parameters and value-type instance methods use `Invoke`.

Plans enumerate supported public **declared** fields, properties, constructors, ordinary methods and events. Accessors and invokers use direct C# calls, including boxed struct mutation and static members. Method lookup uses exact parameter types. For by-reference parameters use `MakeByRefType()` and pass a reusable object array to receive updates. Event descriptors expose `Add` and `Remove`. The `Attributes` list includes representable declared attributes, their constructor signatures and arguments, and named arguments, without running attribute constructors. Unsupported attribute constants and inaccessible attribute types are omitted. Target exceptions propagate directly.

Non-public access, indexers, generic method definitions, ref-like and pointer signatures, and runtime binder conversions require other APIs. Construction is omitted for source partial types and for constructors that cannot satisfy required members. `HasCompleteInstanceAccessors` lets libraries distinguish source types whose declared instance fields and properties can all be bound from the plan.
## Named member access

```csharp
using Soenneker.Gen.Reflection;

int age = person.ReadPropertyGen<int>(nameof(Person.Age));
person.WritePropertyGen(nameof(Person.Age), age + 1);
var balance = account.ReadFieldGen<decimal>(nameof(Account.Balance));
account.WriteFieldGen(nameof(Account.Balance), balance + 10m);
object? receipt = account.InvokeMethodGen(nameof(Account.Deposit), 10m);
```

Use these extension methods in place of repeated public member lookup and access. The generator inspects calls in the consuming project and emits direct C# access for eligible class receivers and constant names (including `nameof`). At execution it checks the actual receiver type. A runtime name and an `object` receiver can reuse a specialization discovered elsewhere in the project.

For other combinations, property and field calls use the runtime type’s case-sensitive `GetProperty` or `GetField`. Missing members throw `MissingMemberException`. Method calls use public instance `InvokeMember` binding for overloads and arguments requiring conversion. Exceptions from invoked methods or property accessors are wrapped in `TargetInvocationException`. A write to a struct operates on the boxed instance. Runtime-only lookup requires the corresponding members to be preserved in trimmed applications.

## Type metadata


```csharp
using Soenneker.Gen.Reflection;

var person = new Person { Name = "Ada", Age = 37 };
TypeInfoGen type = person.GetTypeGen();

Console.WriteLine(type.Name);             // Person
Console.WriteLine(type.IsReferenceType);  // True

PropertyInfoGen? name = type.GetProperty("Name");
if (name.HasValue && name.Value.CanRead)
{
    Console.WriteLine(name.Value.GetValue(person));
}
```

The generator discovers the compile-time receiver type and emits a more-specific extension overload that returns precomputed metadata. The receiver is not inspected at runtime, so a null reference can still be used to obtain its compile-time type metadata; member getters still require a valid compatible instance.

## Available metadata

`TypeInfoGen` exposes:

- `Name`, `FullName`, and `AssemblyQualifiedName`
- value/reference, generic, and nullable flags
- nullable underlying-type and generic-argument summaries
- declared `Fields`, `Properties`, and ordinary `Methods`
- exact-name `GetField`, `GetProperty`, and `GetMethod` lookups

Public fields and properties receive generated getter delegates. Writable public fields and ordinary public setters also receive setter delegates. Non-public members remain metadata-only, and `init`-only properties are readable but are not exposed as writable.

```csharp
PropertyInfoGen age = type.GetProperty("Age").Value;
age.SetValue(person, 38);

FieldInfoGen? field = type.GetField("PublicField");
object? value = field?.GetValue(person);
```

Method metadata includes the name, return type, static flag, and parameter types. It does not invoke methods. When methods are overloaded, `GetMethod(name)` returns the first declared match; inspect `Methods` when the signature matters.

## Metadata scope and limitations

- Metadata is generated only for types the generator can resolve from C# `GetTypeGen()` calls, plus a small set of built-in primitive types used by the generated support code.
- Member lookup is case-sensitive and covers members declared directly on the type. It is not a replacement for every `System.Reflection` binding or inheritance option.
- Property and field accessors box values through `object`; use direct access in performance-critical paths.
- Generated accessors enforce normal C# accessibility and type casts. Passing an object or assigned value of the wrong type throws the usual cast exception.
- The metadata API does not create objects, inspect attributes, or invoke methods. Use `InvokeMethodGen` for named public instance invocation.

## Benchmarks

Run the BenchmarkDotNet project in Release mode. The named access benchmarks include lookup on each reflection call. The Read category measures cached accessors, including a typed delegate created from reflection. The Fallback category uses a runtime name with no generated case.

```bash
dotnet run -c Release --project test/Soenneker.Gen.Reflection.Benchmarks -- --filter "*"
```

## Inspect generated files

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>$(BaseIntermediateOutputPath)Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
```
