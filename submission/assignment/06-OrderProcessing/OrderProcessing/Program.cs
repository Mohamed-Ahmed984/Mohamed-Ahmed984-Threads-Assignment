class Program
{
    public static Task Cancel(Order o, CancellationToken ct)
    {
        o.Status = OrderStatus.Pending;
        o.FailureReason = "Cancelled";
        return new OrderRepository().SaveAsync(o, ct);
    }

    static async Task Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("1 Validation | 2 Processing | 3 Checkout | 4 Scale | 5 All");
            var choice = Console.ReadLine();
            args = [choice == "5" ? "all" : "phase" + choice];
        }
        string[] modes = args[0] == "all" ? ["phase1", "phase2", "phase3", "phase4"] : [args[0]];
        foreach (var mode in modes)
        {
            using var cts = new CancellationTokenSource();
            void Stop(object? sender, ConsoleCancelEventArgs e) { e.Cancel = true; cts.Cancel(); }
            Console.CancelKeyPress += Stop;
            if (args.Length == 3 && args[1] == "--cancel-after") cts.CancelAfter(int.Parse(args[2]));
            try
            {
                switch (mode)
                {
                    case "phase1": await Phase1Runner.RunAsync(cts.Token); break;
                    case "phase2": await Phase2.Phase2Runner.RunAsync(cts.Token); break;
                    case "phase3": await Phase3.Phase3Runner.RunAsync(cts.Token); break;
                    case "phase4": await Phase4.Phase4Runner.RunAsync(cts.Token); break;
                    case "experiments": await Phase3Runner.ExperimentsAsync(cts.Token); break;
                    default: throw new ArgumentException("Unknown phase");
                }
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                var saved = await JsonFileStore.ReadAsync<Order>(Orders, CancellationToken.None);
                int count = saved.Count(o => o.FailureReason == "Cancelled");
                Log.Info($"Run cancelled — {saved.Count-count} orders finished, {count} cancelled.");
                break;
            }
            finally { Console.CancelKeyPress -= Stop; }
        }
    }
}
