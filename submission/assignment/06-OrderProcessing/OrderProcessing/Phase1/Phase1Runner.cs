namespace Phase1;

class Phase1Runner
{
    public static async Task RunAsync(CancellationToken ct)
    {
        await DataSeeder.ResetAsync(ct);
        var incoming = new IncomingOrderRepository();
        var orders = await incoming.GetAllAsync(ct);
        var sync = new SyncOrderValidator();
        var validator = new OrderValidator();
        var repo = new OrderRepository();
        Log.Start();
        var sw = Stopwatch.StartNew();
        foreach (var o in orders)
        {
            ct.ThrowIfCancellationRequested();
            try { sync.ValidateOrder(o, ct); }
            catch (OperationCanceledException) { await Program.Cancel(o, CancellationToken.None); throw; }
        }
        sw.Stop();
        Log.Stats("Sync Time", sw);
        await DataSeeder.ResetAsync(ct);
        orders = await incoming.GetAllAsync(ct);
        Log.Start();
        var clock = Stopwatch.StartNew();
        var validationTime = new Stopwatch();
        foreach (var o in orders)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                validationTime.Start();
                await validator.ValidateOrderAsync(o, ct);
                validationTime.Stop();
                await repo.SaveAsync(o, ct);
            }
            catch (OperationCanceledException) { await Program.Cancel(o, CancellationToken.None); throw; }
        }
        clock.Stop();
        Log.Stats("Async Time", clock);
        Log.Stats("Async validation only", validationTime);
        var valid = await repo.GetByStatusAsync(OrderStatus.Validated, ct);
        var rejected = await repo.GetByStatusAsync(OrderStatus.Rejected, ct);
        Log.Info($"===== Validation Summary ===== Total Orders: {valid.Count + rejected.Count}");
        Log.Info($"Validated: {valid.Count} Rejected: {rejected.Count}");
        foreach (var o in rejected) Log.Info($"Order #{o.Id}: {o.FailureReason}");
        Log.Info($"Sync Time: {sw.Elapsed.TotalSeconds:F1} seconds | Async Time: {clock.Elapsed.TotalSeconds:F1} seconds");
        Log.Info($"orders.json now contains {(await repo.GetAllAsync(ct)).Count} records.");
    }
}
