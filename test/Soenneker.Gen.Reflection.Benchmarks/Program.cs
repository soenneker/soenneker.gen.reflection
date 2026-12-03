using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(PropertyBenchmarks).Assembly).Run(args);
