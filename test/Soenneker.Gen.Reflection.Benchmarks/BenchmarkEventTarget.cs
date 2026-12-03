using System;

public class BenchmarkEventTarget
{
    public int Changes { get; private set; }
    public event Action Changed { add => Changes++; remove => Changes--; }
}
