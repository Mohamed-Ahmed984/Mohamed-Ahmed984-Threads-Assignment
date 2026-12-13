# LockingResearch

Mohamed Ahmed

1. Monitor gives one thread at a time access to a critical section and supports condition signalling.
2. For an ordinary object, lock uses Monitor.Enter with a flag and Monitor.Exit inside finally. For System.Threading.Lock in C# 13+, it uses EnterScope instead.
3. lock handles release on exceptions and waits for entry. Direct Monitor calls need explicit cleanup and allow timed entry.
4. TryEnter limits a wait. Wait releases the lock while waiting for a condition and reacquires it on return. Pulse wakes one waiter after a change. Recheck the condition in a loop.
5. Equivalent alternatives with a shared object gate and integer count

```cs
lock (gate) { count++; }

bool entered = false;
try
{
    Monitor.Enter(gate, ref entered);
    count++;
}
finally
{
    if (entered) Monitor.Exit(gate);
}
```

[Monitor](https://learn.microsoft.com/dotnet/api/system.threading.monitor) · [lock](https://learn.microsoft.com/dotnet/csharp/language-reference/statements/lock)
