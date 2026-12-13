namespace Phase4;

static class Phase4Runner
{
    static async Task<Order> Process(OrderProcessor processor, Order order, CancellationToken ct)
    {
        await processor.ProcessOrderAsync(order, ct);
        return order;
    }

    public static async Task RunAsync(CancellationToken ct)
    {
        await DataSeeder.ResetAsync(ct);
        var orders = await new IncomingOrderRepository().GetAllAsync(ct);
        var processor = new Phase3Runner().Processor;
        var sw = Stopwatch.StartNew();
        int count = 0;
        var tasks = new List<Task<Order>>();
        foreach (var o in orders)
        {
            if (ct.IsCancellationRequested) break;
            tasks.Add(Process(processor, o, ct));
        }
        await foreach (var task in Task.WhenEach(tasks))
        {
            var o = await task;
            var reason = o.FailureReason == null ? "" : $" ({o.FailureReason})";
            Log.Info($"[{++count,2}/20] Order #{o.Id} -> {o.Status}{reason} after {sw.Elapsed.TotalSeconds:F1} s");
        }
        ct.ThrowIfCancellationRequested();
        foreach (var group in orders.GroupBy(o => o.Status))
            Log.Success($"{group.Key}: {group.Count()}");

        var dashboard = new CustomerDashboardService([99]);
        foreach (int id in new[] { 3, 99 })
        {
            Log.Start();
            sw.Restart();
            try
            {
                var data = await dashboard.LoadAsync(id, ct);
                Log.Info($"{data.Customer.Name}: " + string.Join(", ", data.Orders.Select(o => $"#{o.Id} {o.Status}")));
                Log.Info("Payments: " + string.Join(", ", data.Payments.Select(p => $"#{p.OrderId} {p.Status}")));
                Log.Info("Emails: " + string.Join(", ", data.Emails.Select(e => $"#{e.OrderId}")));
            }
            catch (AggregateException e)
            {
                foreach (var ex in e.InnerExceptions) Log.Error(ex.Message);
            }
            Log.Stats($"Dashboard #{id}", sw);
        }

        var shipping = new ShippingQuoteService(new FastShip(6), new CairoExpress(6), new NileCourier(6));
        foreach (var o in orders.Take(6))
        {
            Log.Start();
            sw.Restart();
            try
            {
                var quote = await shipping.GetFastestQuoteAsync(o, ct);
                Log.Stats($"Quote #{o.Id}: {quote.Carrier} {quote.Price:F2} ({quote.ElapsedMs} ms)", sw);
            }
            catch (ShippingProviderUnavailableException e) { Log.Error($"Quote #{o.Id}: {e.Message}"); }
        }
        Scale.Fraud(ct);
        await Scale.ResendAsync(new EmailService(new()), ct);
    }
}
