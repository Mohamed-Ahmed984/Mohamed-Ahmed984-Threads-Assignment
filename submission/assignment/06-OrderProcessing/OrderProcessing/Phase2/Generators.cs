namespace Phase2;

class InvoiceGenerator
{
    public async Task GenerateAsync(Order o, CancellationToken ct)
    {
        var checksum = await Task.Run(() =>
        {
            long hash = o.Id;
            for (int i = 0; i < 20_000_000; i++)
            {
                if (i % 10000 == 0) ct.ThrowIfCancellationRequested();
                hash = (hash * 31 + i) % 1000000007;
            }
            return hash;
        }, ct);
        await File.WriteAllTextAsync(Path.Combine(Root, "invoices", $"invoice_{o.Id}.txt"),
            $"Order #{o.Id} | Total {o.TotalAmount:F2} | Render {checksum}", ct);
    }
}

class ReportGenerator
{
    public async Task<Report> GenerateAsync(CancellationToken ct)
    {
        var orders = await new OrderRepository().GetAllAsync(ct);
        var done = orders.Where(o => o.Status == OrderStatus.Completed).ToList();
        var top = done.SelectMany(o => o.Items).GroupBy(i => i.ProductId)
            .Select(g => new { Id = g.Key, Qty = g.Sum(x => x.Quantity) })
            .OrderByDescending(x => x.Qty).ThenBy(x => x.Id).FirstOrDefault();
        var report = new Report
        {
            TotalOrders = orders.Count, CompletedCount = done.Count,
            FailedCount = orders.Count(o => o.Status == OrderStatus.Failed),
            RejectedCount = orders.Count(o => o.Status == OrderStatus.Rejected),
            PaymentFailedCount = orders.Count(o => o.Status == OrderStatus.PaymentFailed),
            TotalRevenue = done.Sum(o => o.TotalAmount),
            AverageOrderValue = done.Count == 0 ? 0 : PricingService.Money(done.Average(o => o.TotalAmount)),
            TopSellingProduct = top == null ? "" : (await new ProductRepository().GetByIdAsync(top.Id, ct))!.Name,
            TopSellingQuantity = top?.Qty ?? 0, GeneratedAt = DateTime.Now
        };
        var path = Path.Combine(Root, "reports", $"report_{report.GeneratedAt:yyyyMMdd_HHmmss}.json");
        await File.WriteAllTextAsync(path + ".tmp", JsonSerializer.Serialize(report, JsonFileStore.Options), ct);
        File.Move(path + ".tmp", path, true);
        return report;
    }
}
