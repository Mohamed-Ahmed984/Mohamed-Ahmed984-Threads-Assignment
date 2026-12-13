namespace Phase1;

partial class ProductRepository
{
    public async Task<bool> ReserveStockUnsafeAsync(int productId, int qty, CancellationToken ct)
    {
        var snapshot = await JsonFileStore.ReadAsync<Product>(Products, ct);
        var product = snapshot.Single(p => p.Id == productId);
        if (product.StockQuantity < qty) return false;
        await Delay.Write("Unsafe reserve", ct);
        await JsonFileStore.UpdateAsync<Product>(Products,
            rows => rows.Single(p => p.Id == productId).StockQuantity = product.StockQuantity - qty, true, ct);
        return true;
    }

    public async Task ReleaseStockAsync(int productId, int qty, CancellationToken ct)
    {
        await Delay.Write("Release", ct);
        await JsonFileStore.UpdateAsync<Product>(Products,
            rows => rows.Single(p => p.Id == productId).StockQuantity += qty, true, ct);
    }
}

class RaceConditionDemo
{
    public static async Task RunAsync(CancellationToken ct)
    {
        var repo = new ProductRepository();
        foreach (bool safe in new[] { false, true })
        {
            await JsonFileStore.UpdateAsync<Product>(Products, rows => rows.Single(p => p.Id == 4).StockQuantity = 1, ct);
            var a = safe ? repo.ReserveStockAsync(4, 1, ct) : repo.ReserveStockUnsafeAsync(4, 1, ct);
            var b = safe ? repo.ReserveStockAsync(4, 1, ct) : repo.ReserveStockUnsafeAsync(4, 1, ct);
            bool first;
            bool second;
            try { first = await a; }
            finally { second = await b; }
            var keyboard = await repo.GetByIdAsync(4, ct);
            Log.Info($"Race safe={safe}: #10={first}, #11={second}, stock={keyboard!.StockQuantity}");
        }
    }
}
