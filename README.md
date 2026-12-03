[![](https://img.shields.io/nuget/v/soenneker.gen.reflection.svg?style=for-the-badge)](https://www.nuget.org/packages/soenneker.gen.reflection/)
[![](https://img.shields.io/github/actions/workflow/status/soenneker/soenneker.gen.reflection/publish-package.yml?style=for-the-badge)](https://github.com/soenneker/soenneker.gen.reflection/actions/workflows/publish-package.yml)
[![](https://img.shields.io/nuget/dt/soenneker.gen.reflection.svg?style=for-the-badge)](https://www.nuget.org/packages/soenneker.gen.reflection/)
[![](https://img.shields.io/github/actions/workflow/status/soenneker/soenneker.gen.reflection/codeql.yml?label=CodeQL&style=for-the-badge)](https://github.com/soenneker/soenneker.gen.reflection/actions/workflows/codeql.yml)

# Soenneker.Gen.Reflection

Generate C# accessors for code that works with members by name. A serializer, for example, can look up a property once and reuse its getter and setter for every object it processes.

```sh
dotnet add package Soenneker.Gen.Reflection
```

## Read and write a property

```csharp
using Soenneker.Gen.Reflection;

var customer = new Customer { Name = "Ada" };
var type = customer.GetTypeGen();
var name = type.GetProperty(nameof(Customer.Name))!.Value;

Console.WriteLine(name.GetValue(customer)); // Ada
name.SetValue(customer, "Grace");
Console.WriteLine(customer.Name);           // Grace
```

Install the package in the project that calls `GetTypeGen()`. The generator sees the receiver’s compile-time type and emits metadata and accessors. Lookup is case-sensitive, covers declared members, and returns null for a missing property. Public getters and ordinary public setters support value access.

Run the [console demo](test/Soenneker.Gen.Reflection.Tests.ConsoleDemo/Program.cs) from the repository root:

```sh
dotnet run --project test/Soenneker.Gen.Reflection.Tests.ConsoleDemo
```

## Choose an entry point

| When you have… | Use |
| --- | --- |
| A typed object and a member name | `customer.ReadPropertyGen<string>("Name")` or `customer.WritePropertyGen("Name", value)`. Supported constant names compile to direct access. Other cases fall back to reflection. |
| A typed object whose members you want to inspect | `customer.GetTypeGen()`. Enumerate its fields, properties, and method signatures. |
| A type whose constructor or method you want to invoke | `GeneratedReflection.GetPlan<Customer>()`. Select the overload by parameter types, then reuse its invoker. A runtime type without a generated plan returns null. |
| A library that already binds a `PropertyInfo` or `FieldInfo` | Register the model with `[assembly: GenerateMemberAccessors(typeof(Customer))]`, then call `GeneratedMemberAccessors.Resolve(member)`. Supply your usual fallback for a missing getter or setter. |

## Explore further

The [test suite](test/Soenneker.Gen.Reflection.Tests) has examples of enum queries, attributes, generic dispatch, and array access. The [package targets](src/Soenneker.Gen.Reflection/Soenneker.Gen.Reflection.targets) list the interceptor switches. The [benchmarks](test/Soenneker.Gen.Reflection.Benchmarks) compare generated operations with their reflection equivalents.
