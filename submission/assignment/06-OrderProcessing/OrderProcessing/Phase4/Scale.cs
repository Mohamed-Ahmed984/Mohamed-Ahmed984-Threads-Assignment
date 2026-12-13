namespace Phase4;

static class Scale
{
    static int Score(int orderId)
    {
        long h = orderId;
        for (int i = 0; i < 100_000; i++)
            h = (h * 31 + i) % 1_000_000_007;
        return (int)(h % 100);
    }

    public static void Fraud(CancellationToken ct)
    {
        var orders = Enumerable.Range(1, 10000).Select(id => new Order { Id = id }).ToArray();
        var expected = new List<int>();
        var sw = Stopwatch.StartNew();
        foreach (var o in orders)
        {
            ct.ThrowIfCancellationRequested();
            if (Score(o.Id) >= 90) expected.Add(o.Id);
        }
        double first = sw.Elapsed.TotalSeconds;
        Log.Info($"Sequential fraud: {first:F3} s, threads=1, pool={ThreadPool.ThreadCount}");
        int cores = Environment.ProcessorCount;
        var ids = new ConcurrentBag<int>();
        var threads = new ConcurrentDictionary<int, byte>();
        sw.Restart();
        Parallel.ForEach(orders, new ParallelOptions { MaxDegreeOfParallelism = cores, CancellationToken = ct }, o =>
        {
            threads.TryAdd(Environment.CurrentManagedThreadId, 0);
            if (Score(o.Id) >= 90) ids.Add(o.Id);
        });
        sw.Stop();
        if (!expected.SequenceEqual(ids.Order())) throw new InvalidOperationException("Flagged IDs differ");
        Log.Info($"Parallel fraud: {sw.Elapsed.TotalSeconds:F3} s, speed-up={first/sw.Elapsed.TotalSeconds:F2}x, threads={threads.Count}, cores={cores}, pool={ThreadPool.ThreadCount}");
        Log.Success($"Flagged {ids.Count}, first five: {string.Join(", ", expected.Take(5))}");
    }

    public static async Task ResendAsync(IEmailService mail, CancellationToken ct)
    {
        int active = 0, peak = 0;
        var gate = new object();
        var options = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct };
        var customer = new Customer { Email = "test@example.com" };
        Log.Start();
        var sw = Stopwatch.StartNew();
        await Parallel.ForEachAsync(Enumerable.Range(1001, 30), options, async (id, token) =>
        {
            lock (gate) peak = Math.Max(peak, ++active);
            try { await mail.SendConfirmationAsync(new Order { Id = id }, customer, token); }
            finally { lock (gate) active--; }
        });
        Log.Stats($"Resent 30 emails, peak={peak}", sw);
    }
}
