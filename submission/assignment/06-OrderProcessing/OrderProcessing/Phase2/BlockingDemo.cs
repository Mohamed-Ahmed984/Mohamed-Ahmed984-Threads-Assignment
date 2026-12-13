namespace Phase2;

static class BlockingDemo
{
    public static void Run(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        Task.Delay(100, ct).Wait(ct);
        Log.Info($"Blocking demo: thread occupied for {watch.ElapsedMilliseconds} ms");
    }
}
