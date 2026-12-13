namespace Phase1;

class CustomerRepository
{
    public async Task<Customer?> GetByIdAsync(int id, CancellationToken ct)
    {
        await Delay.Query($"Customer #{id}", ct);
        return (await JsonFileStore.ReadAsync<Customer>(Customers, ct)).Find(c => c.Id == id);
    }
}

class CouponRepository
{
    public async Task<Coupon?> GetByCodeAsync(string code, CancellationToken ct)
    {
        await Delay.Query(code, ct);
        return (await JsonFileStore.ReadAsync<Coupon>(Coupons, ct))
            .Find(c => c.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
    }
}

partial class ProductRepository
{
    public async Task<Product?> GetByIdAsync(int id, CancellationToken ct)
    {
        await Delay.Query($"Product #{id}", ct);
        return (await JsonFileStore.ReadAsync<Product>(Products, ct)).Find(p => p.Id == id);
    }

    public async Task<bool> ReserveStockAsync(int productId, int qty, CancellationToken ct)
    {
        await Delay.Write("Reserve", ct);
        bool reserved = false;
        await JsonFileStore.UpdateAsync<Product>(Products, rows =>
        {
            var p = rows.Find(x => x.Id == productId);
            if (p == null || p.StockQuantity < qty) return;
            p.StockQuantity -= qty;
            reserved = true;
        }, true, ct);
        return reserved;
    }
}

class IncomingOrderRepository
{
    public async Task<List<Order>> GetAllAsync(CancellationToken ct)
    {
        await Delay.Query("Incoming orders", ct);
        return await JsonFileStore.ReadAsync<Order>(Incoming, ct);
    }
}

class OrderRepository(IEnumerable<int>? failSaveForOrderIds = null)
{
    public async Task SaveAsync(Order order, CancellationToken ct)
    {
        await Delay.Write($"Order #{order.Id}", ct);
        if (order.Status == OrderStatus.Completed && failSaveForOrderIds?.Contains(order.Id) == true)
            throw new DatabaseWriteException("Connection lost during commit");
        await JsonFileStore.UpdateAsync<Order>(Orders, rows =>
        {
            rows.RemoveAll(x => x.Id == order.Id);
            rows.Add(order);
        }, true, ct);
    }

    public async Task<List<Order>> GetAllAsync(CancellationToken ct)
    {
        await Delay.Query("Orders", ct);
        return await JsonFileStore.ReadAsync<Order>(Orders, ct);
    }

    public async Task<List<Order>> GetByStatusAsync(OrderStatus s, CancellationToken ct) =>
        (await GetAllAsync(ct)).FindAll(o => o.Status == s);
}
