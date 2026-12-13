namespace Phase1;

class SyncCustomerRepository
{
    public Customer? GetById(int id, CancellationToken ct)
    {
        Delay.Sleep($"Customer #{id}", ct, 200, Random.Shared.Next(300, 601));
        return (JsonFileStore.Read<Customer>(Customers)).Find(c => c.Id == id);
    }
}

class SyncCouponRepository
{
    public Coupon? GetByCode(string code, CancellationToken ct)
    {
        Delay.Sleep(code, ct, 200, Random.Shared.Next(300, 601));
        return (JsonFileStore.Read<Coupon>(Coupons))
            .Find(c => c.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
    }
}

class SyncProductRepository
{
    public Product? GetById(int id, CancellationToken ct)
    {
        Delay.Sleep($"Product #{id}", ct, 200, Random.Shared.Next(300, 601));
        return (JsonFileStore.Read<Product>(Products)).Find(p => p.Id == id);
    }

}


class SyncOrderValidator
{
    public void ValidateOrder(Order order, CancellationToken ct)
    {
        order.FailureReason = Check(order, ct);
        order.Status = order.FailureReason == null ? OrderStatus.Validated : OrderStatus.Rejected;
    }

    private string? Check(Order order, CancellationToken ct)
    {
        var customer = new SyncCustomerRepository().GetById(order.CustomerId, ct);
        if (customer == null) return $"Customer #{order.CustomerId} not found";
        if (!customer.IsActive) return "Customer is inactive";
        var products = new List<Product>();
        foreach (var item in order.Items)
        {
            var product = new SyncProductRepository().GetById(item.ProductId, ct);
            if (product == null) return $"Product #{item.ProductId} not found";
            products.Add(product);
        }
        for (int i = 0; i < products.Count; i++)
            if (products[i].StockQuantity < order.Items[i].Quantity)
                return $"Insufficient stock for '{products[i].Name}'";

        if (order.CouponCode is string code)
        {
            var coupon = new SyncCouponRepository().GetByCode(code, ct);
            if (coupon == null) return $"Coupon '{code}' does not exist";
            if (coupon.ExpiryDate < DateTime.Today) return $"Coupon '{code}' has expired";
        }
        return null;
    }
}
