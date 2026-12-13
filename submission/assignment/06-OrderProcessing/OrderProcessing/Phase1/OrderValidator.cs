namespace Phase1;

class OrderValidator
{
    public async Task ValidateOrderAsync(Order order, CancellationToken ct)
    {
        order.FailureReason = await CheckAsync(order, ct);
        order.Status = order.FailureReason == null ? OrderStatus.Validated : OrderStatus.Rejected;
    }

    private async Task<string?> CheckAsync(Order order, CancellationToken ct)
    {
        var customer = await new CustomerRepository().GetByIdAsync(order.CustomerId, ct);
        if (customer == null) return $"Customer #{order.CustomerId} not found";
        if (!customer.IsActive) return "Customer is inactive";
        var products = new List<Product>();
        foreach (var item in order.Items)
        {
            var product = await new ProductRepository().GetByIdAsync(item.ProductId, ct);
            if (product == null) return $"Product #{item.ProductId} not found";
            products.Add(product);
        }
        for (int i = 0; i < products.Count; i++)
            if (products[i].StockQuantity < order.Items[i].Quantity)
                return $"Insufficient stock for '{products[i].Name}'";

        if (order.CouponCode is string code)
        {
            var coupon = await new CouponRepository().GetByCodeAsync(code, ct);
            if (coupon == null) return $"Coupon '{code}' does not exist";
            if (coupon.ExpiryDate < DateTime.Today) return $"Coupon '{code}' has expired";
        }
        return null;
    }
}
