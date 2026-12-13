namespace Phase3;

// Synchronous comparison with injected faults disabled.
class SyncOrderProcessor
{
    public void Process(Order o, CancellationToken ct)
    {
        bool held = false;
        try
        {
            var c = new SyncCustomerRepository().GetById(o.CustomerId, ct);
            if (c == null || !c.IsActive)
            {
                o.Status = OrderStatus.Rejected;
                o.FailureReason = c == null ? $"Customer #{o.CustomerId} not found" : "Customer is inactive";
                Save(o, ct);
                return;
            }
            Delay.Sleep("Reserve", ct, 200, 100, 400);
            JsonFileStore.Update<Product>(Products, rows =>
            {
                foreach (var item in o.Items)
                {
                    var p = rows.Single(x => x.Id == item.ProductId);
                    if (p.StockQuantity < item.Quantity)
                    {
                        o.FailureReason = $"Insufficient stock for '{p.Name}'";
                        return;
                    }
                }
                foreach (var item in o.Items)
                    rows.Single(x => x.Id == item.ProductId).StockQuantity -= item.Quantity;
            }, ct);
            held = o.FailureReason == null;
            Delay.Sleep("Commit", ct, 200);
            if (!held)
            {
                o.Status = OrderStatus.Rejected;
                Save(o, ct);
                return;
            }
            Price(o, ct);
            Delay.Sleep("Payment", ct, 800, 500, 700);
            string id = "TXN-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
            JsonFileStore.Update<PaymentTransaction>(Payments, rows => rows.Add(new()
                { OrderId = o.Id, Amount = o.TotalAmount, TransactionId = id, CreatedAt = DateTime.Now,
                    Status = PaymentStatus.Captured }), ct);
            o.TransactionId = id;
            o.Status = OrderStatus.Completed;
            Save(o, ct);
            Delay.Sleep("Email", ct, 200, 300, 500);
            JsonFileStore.Update<EmailMessage>(Emails, rows => rows.Add(EmailService.Message(o, c, 1)), ct);
        }
        catch (OperationCanceledException)
        {
            if (held) JsonFileStore.Update<Product>(Products, rows =>
            {
                foreach (var i in o.Items) rows.Single(p => p.Id == i.ProductId).StockQuantity += i.Quantity;
            }, CancellationToken.None);
            if (o.TransactionId != null) JsonFileStore.Update<PaymentTransaction>(Payments,
                rows => rows.Single(p => p.OrderId == o.Id).Status = PaymentStatus.Refunded, CancellationToken.None);
            o.Status = OrderStatus.Pending;
            o.FailureReason = "Cancelled";
            Save(o, CancellationToken.None);
        }
    }

    static void Save(Order o, CancellationToken ct)
    {
        Delay.Sleep("Save", ct, 200, 100, 400, 200);
        JsonFileStore.Update<Order>(Orders, rows => { rows.RemoveAll(x => x.Id == o.Id); rows.Add(o); }, ct);
    }

    static void Price(Order o, CancellationToken ct)
    {
        Delay.Sleep("Subtotal", ct, 200, Random.Shared.Next(300,601));
        var products = JsonFileStore.Read<Product>(Products);
        foreach (var i in o.Items) i.UnitPrice = products.Single(p => p.Id == i.ProductId).Price;
        o.SubTotal = PricingService.Money(o.Items.Sum(i => i.UnitPrice * i.Quantity));
        Delay.Sleep("Discount", ct, 150, 300, Random.Shared.Next(500,1501));
        var customer = new SyncCustomerRepository().GetById(o.CustomerId, ct)!;
        int percent = (int)customer.LoyaltyTier * 5;
        if (o.CouponCode != null)
            percent += new SyncCouponRepository().GetByCode(o.CouponCode, ct)!.DiscountPercent;
        o.Discount = PricingService.Money(o.SubTotal * Math.Min(30, percent) / 100);
        Delay.Sleep("Shipping", ct, 150, 300, Random.Shared.Next(500,1501));
        o.ShippingCost = PricingService.Shipping(o, products);
        o.TotalAmount = PricingService.Money(o.SubTotal - o.Discount + o.ShippingCost);
    }
}
