namespace Phase2;

class PricingService(IEnumerable<int> failShippingForOrderIds)
{
    public static decimal Money(decimal x) => Math.Round(x, 2, MidpointRounding.AwayFromZero);

    public async Task<decimal> CalculateSubTotalAsync(Order o, CancellationToken ct)
    {
        await Delay.Query("Pricing", ct);
        var products = await JsonFileStore.ReadAsync<Product>(Products, ct);
        foreach (var item in o.Items)
            item.UnitPrice = products.Single(p => p.Id == item.ProductId).Price;
        return Money(o.Items.Sum(i => i.Quantity * i.UnitPrice));
    }

    public async Task<decimal> GetDiscountAsync(Order o, CancellationToken ct)
    {
        await Delay.Api("Discount", ct);
        var customer = await new CustomerRepository().GetByIdAsync(o.CustomerId, ct);
        int percent = (int)customer!.LoyaltyTier * 5;
        if (o.CouponCode is string code)
        {
            var coupon = await new CouponRepository().GetByCodeAsync(code, ct);
            if (coupon == null) throw new InvalidCouponException($"Coupon '{code}' does not exist");
            if (coupon.ExpiryDate < DateTime.Today) throw new InvalidCouponException($"Coupon '{code}' has expired");
            percent += coupon.DiscountPercent;
        }
        return Money(o.SubTotal * Math.Min(percent, 30) / 100);
    }

    public static decimal Shipping(Order o, List<Product> products)
    {
        if (o.SubTotal >= 1000) return 0;
        var kg = o.Items.Sum(i => i.Quantity * products.Single(p => p.Id == i.ProductId).WeightKg);
        return Money(5 + 1.5m * o.Items.Sum(i => i.Quantity) + 2 * kg);
    }

    public async Task<decimal> CalculateShippingCostAsync(Order o, CancellationToken ct)
    {
        await Delay.Step("Shipping handshake", 150, ct);
        if (failShippingForOrderIds.Contains(o.Id))
            throw new ShippingProviderUnavailableException("Shipping provider unavailable");
        await Delay.Response("Shipping", ct);
        return Shipping(o, await JsonFileStore.ReadAsync<Product>(Products, ct));
    }

    public async Task<decimal> CalculateTotalAsync(Order o, CancellationToken ct)
    {
        await new OrderPricer(this).PriceOrderAsync(o, ct);
        return o.TotalAmount;
    }
}

class OrderPricer(PricingService pricing)
{
    public async Task PriceOrderAsync(Order o, CancellationToken ct)
    {
        o.SubTotal = await pricing.CalculateSubTotalAsync(o, ct);
        var discount = pricing.GetDiscountAsync(o, ct);
        var shipping = pricing.CalculateShippingCostAsync(o, ct);
        try { o.Discount = await discount; }
        finally { o.ShippingCost = await shipping; }
        o.TotalAmount = PricingService.Money(o.SubTotal - o.Discount + o.ShippingCost);
    }

    public async Task PriceOrderSequentialAsync(Order o, CancellationToken ct)
    {
        o.SubTotal = await pricing.CalculateSubTotalAsync(o, ct);
        o.Discount = await pricing.GetDiscountAsync(o, ct);
        o.ShippingCost = await pricing.CalculateShippingCostAsync(o, ct);
        o.TotalAmount = PricingService.Money(o.SubTotal - o.Discount + o.ShippingCost);
    }
}
