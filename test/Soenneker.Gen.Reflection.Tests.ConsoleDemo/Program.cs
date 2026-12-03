using Soenneker.Gen.Reflection;
using Soenneker.Gen.Reflection.Tests.ConsoleDemo;

var customer = new Customer { Name = "Ada" };
var type = customer.GetTypeGen();
var name = type.GetProperty(nameof(Customer.Name))!.Value;

Console.WriteLine($"{type.Name}.{name.Name} = {name.GetValue(customer)}");
name.SetValue(customer, "Grace");
Console.WriteLine($"customer.Name = {customer.Name}");
