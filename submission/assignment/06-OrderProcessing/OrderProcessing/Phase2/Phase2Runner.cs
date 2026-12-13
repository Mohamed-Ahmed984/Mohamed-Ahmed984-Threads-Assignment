namespace Phase2;

class OrderProcessorV2(OrderPricer pricer)
{
    readonly List<OrderItem> held = [];
    readonly ProductRepository products = new();
    readonly OrderRepository repo = new();
    readonly InvoiceGenerator invoice = new();

    public async Task ReleaseAsync(CancellationToken ct)
    {
        while (held.Count > 0)
        {
            var i = held[^1];
            await products.ReleaseStockAsync(i.ProductId, i.Quantity, ct);
            held.RemoveAt(held.Count - 1);
        }
    }

    public async Task<bool> ProcessValidatedOrderAsync(Order o, CancellationToken ct)
    {
        foreach (var i in o.Items)
        {
            if (!await products.ReserveStockAsync(i.ProductId, i.Quantity, ct))
            {
                await ReleaseAsync(ct);
                o.Status = OrderStatus.Rejected;
                var p = await products.GetByIdAsync(i.ProductId, ct);
                o.FailureReason = $"Insufficient stock for '{p!.Name}'";
                await repo.SaveAsync(o, ct);
                return false;
            }
            held.Add(i);
        }
        await pricer.PriceOrderAsync(o, ct);
        await invoice.GenerateAsync(o, ct);
        o.Status = OrderStatus.Completed;
        await repo.SaveAsync(o, ct);
        return true;
    }
}

class Phase2Runner
{
    static async Task Validate(Order o, CancellationToken ct)
    {
        try
        {
            await new OrderValidator().ValidateOrderAsync(o, ct);
            await new OrderRepository().SaveAsync(o, ct);
        }
        catch (OperationCanceledException) { await Program.Cancel(o, CancellationToken.None); }
    }

    public static async Task RunAsync(CancellationToken ct)
    {
        await DataSeeder.ResetAsync(ct);
        BlockingDemo.Run(ct);
        await RaceConditionDemo.RunAsync(ct);
        await DataSeeder.ResetAsync(ct);
        var orders = await new IncomingOrderRepository().GetAllAsync(ct);
        var pricer = new OrderPricer(new PricingService([7]));
        Log.Start();
        var sw = Stopwatch.StartNew();
        await pricer.PriceOrderSequentialAsync(orders[0], ct);
        Log.Stats("Sequential pricing", sw);
        Log.Start();
        sw.Restart();
        await pricer.PriceOrderAsync(orders[0], ct);
        Log.Stats("Concurrent pricing", sw);
        orders = await new IncomingOrderRepository().GetAllAsync(ct);
        Log.Start();
        sw.Restart();
        var validation = orders.Select(o => Validate(o, ct)).ToList();
        foreach (var task in validation) await task;
        ct.ThrowIfCancellationRequested();
        var valid = orders.Where(o => o.Status == OrderStatus.Validated).ToList();
        var jobs = new List<Task<bool>>();
        var workers = new List<OrderProcessorV2>();
        foreach (var o in valid)
        {
            if (ct.IsCancellationRequested) break;
            var worker = new OrderProcessorV2(pricer);
            workers.Add(worker);
            jobs.Add(worker.ProcessValidatedOrderAsync(o, ct));
            if (jobs.Count == 1) Log.Info($"First task: {jobs[0].Status}");
        }
        try { await Task.Delay(1000, ct); }
        catch (OperationCanceledException) { /* Drain and compensate below. */ }
        Log.Info("Running: " + string.Join(", ", jobs.Select(t => t.Status)));
        int index = 0;
        foreach (var job in jobs)
        {
            var o = valid[index];
            try { await job; }
            catch (Exception e)
            {
                Log.Error($"Order #{o.Id} {job.Status}: {e.Message}");
                await workers[index].ReleaseAsync(CancellationToken.None);
                if (e is OperationCanceledException) await Program.Cancel(o, CancellationToken.None);
                else
                {
                    o.Status = OrderStatus.Failed;
                    o.FailureReason = e.Message;
                    await new OrderRepository().SaveAsync(o, CancellationToken.None);
                }
            }
            index++;
        }
        Log.Info("Final: " + string.Join(", ", jobs.Select(t => t.Status)));
        Log.Stats("Concurrent processing", sw);
        ct.ThrowIfCancellationRequested();
        Log.Info($"Saved orders: {(await new OrderRepository().GetAllAsync(ct)).Count}");
        var report = new ReportGenerator().GenerateAsync(ct);
        Log.Info("Generating report...");
        Log.Info(JsonSerializer.Serialize(await report, JsonFileStore.Options));
    }
}
