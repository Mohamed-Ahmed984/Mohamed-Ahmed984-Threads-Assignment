namespace Phase3;

class Phase3Runner(bool failures = true)
{
    public readonly OrderProcessor Processor = new(new CustomerService(), new InventoryService(),
        new PricingService([]), new PaymentGateway(failures ? [5] : [], failures ? [8] : []),
        new OrderRepository(failures ? [13] : []),
        new EmailService(failures ? new() { [3] = 2, [17] = int.MaxValue } : new()));

    static async Task Batch(List<Order> list, bool faults, CancellationToken ct)
    {
        var runner = new Phase3Runner(faults);
        var tasks = new List<Task<bool>>();
        foreach (var o in list)
        {
            if (ct.IsCancellationRequested) break;
            tasks.Add(runner.Processor.ProcessOrderAsync(o, ct));
        }
        foreach (var task in tasks) await task;
        ct.ThrowIfCancellationRequested();
    }

    static async Task Compare(bool sync, CancellationToken ct)
    {
        await DataSeeder.ResetAsync(ct);
        var orders = (await new IncomingOrderRepository().GetAllAsync(ct)).Take(10).ToList();
        Log.Start();
        var watch = Stopwatch.StartNew();
        if (sync)
        {
            var threads = new List<Thread>();
            foreach (var o in orders)
            {
                if (ct.IsCancellationRequested) break;
                var t = new Thread(() => new SyncOrderProcessor().Process(o, ct));
                threads.Add(t);
                t.Start();
            }
            foreach (var t in threads) t.Join();
        }
        else await Batch(orders, false, ct);
        ct.ThrowIfCancellationRequested();
        Log.Stats(sync ? "Sync checkout" : "Async checkout", watch);
        Log.Info($"Comparison: {orders.Count(x => x.Status == OrderStatus.Completed)} completed, {orders.Count(x => x.Status == OrderStatus.Rejected)} rejected");
    }

    public static async Task RunAsync(CancellationToken ct)
    {
        await DataSeeder.ResetAsync(ct);
        var orders = await new IncomingOrderRepository().GetAllAsync(ct);
        await Batch(orders, true, ct);
        foreach (var o in (await new OrderRepository().GetAllAsync(ct)).OrderBy(o => o.Id))
            Log.Info($"#{o.Id,2} {o.Status,-14} {o.TotalAmount,8:F2} {o.FailureReason}");
    }

    public static async Task ExperimentsAsync(CancellationToken ct)
    {
        await Compare(true, ct);
        await Compare(false, ct);
        await FireDemo.RunAsync(ct);
    }
}
