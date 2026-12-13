namespace Shared.Storage;

static class DataSeeder
{
    static Customer C(int id, string name, LoyaltyTier tier) => new()
    {
        Id = id, Name = name, Email = name.ToLowerInvariant().Replace(' ', '.') + "@example.com",
        LoyaltyTier = tier, IsActive = id != 4
    };
    static Product P(int id, string name, decimal price, int stock, decimal kg) =>
        new() { Id = id, Name = name, Price = price, StockQuantity = stock, WeightKg = kg };
    static Coupon Code(string name, int percent, int days) =>
        new() { Code = name, DiscountPercent = percent, ExpiryDate = DateTime.Today.AddDays(days) };
    static Order O(int id, int customer, string? coupon, params (int product, int count)[] lines) =>
        new() { Id = id, CustomerId = customer, CouponCode = coupon, CreatedAt = DateTime.Now,
            Items = lines.Select(x => new OrderItem { ProductId = x.product, Quantity = x.count }).ToList() };

    static async Task Seed<T>(string file, List<T> rows, CancellationToken ct)
    {
        await JsonFileStore.UpdateAsync<T>(file, x => x.AddRange(rows), ct);
        Log.Info($"[Seeder] {file} -> {rows.Count} records");
    }

    public static async Task ResetAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (Directory.Exists(Root)) Directory.Delete(Root, true);
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Path.Combine(Root, "invoices"));
        Directory.CreateDirectory(Path.Combine(Root, "reports"));
        await Seed<Customer>(Customers, [
            C(1,"Ahmed Ali",LoyaltyTier.Gold), C(2,"Sara Mohamed",LoyaltyTier.Silver),
            C(3,"Omar Hassan",LoyaltyTier.Bronze), C(4,"Mona Ibrahim",LoyaltyTier.Silver),
            C(5,"Youssef Adel",LoyaltyTier.Gold), C(6,"Nour Khaled",LoyaltyTier.Bronze),
            C(7,"Karim Samir",LoyaltyTier.Silver), C(8,"Laila Mahmoud",LoyaltyTier.Gold),
            C(9,"Hassan Tarek",LoyaltyTier.Bronze), C(10,"Dina Fathy",LoyaltyTier.Silver)], ct);
        await Seed<Product>(Products, [P(1,"Laptop",1200,10,2.2m), P(2,"Smartphone",800,15,.4m),
            P(3,"Wireless Mouse",25,2,.1m), P(4,"Mechanical Keyboard",90,1,.9m),
            P(5,"USB-C Hub",45,30,.2m), P(6,"Headphones",150,12,.3m),
            P(7,"27\" Monitor",350,6,5), P(8,"Webcam",70,20,.2m)], ct);
        await Seed<Coupon>(Coupons, [Code("SAVE10",10,180), Code("WELCOME15",15,90),
            Code("FLASH20",20,7), Code("OLD20",20,-30)], ct);
        await Seed<Order>(Incoming, [
            O(1,1,"SAVE10",(1,1),(3,1)), O(2,2,null,(2,1)), O(3,3,"WELCOME15",(5,2),(8,1)),
            O(4,4,null,(6,1)), O(5,5,null,(7,1)), O(6,6,"FLASH20",(5,1)), O(7,7,null,(6,1),(8,1)),
            O(8,8,"SAVE10",(1,1)), O(9,9,null,(3,5)), O(10,10,null,(4,1)), O(11,1,null,(4,1)),
            O(12,2,"OLD20",(2,1)), O(13,3,null,(6,2)), O(14,5,"WELCOME15",(8,2),(5,1)),
            O(15,99,null,(2,1)), O(16,6,null,(7,1),(5,1)), O(17,7,"SAVE10",(2,1)),
            O(18,8,"FAKE50",(6,1)), O(19,9,null,(8,1)), O(20,10,"FLASH20",(1,1),(6,1))], ct);
        await Seed<Order>(Orders, [], ct);
        await Seed<PaymentTransaction>(Payments, [], ct);
        await Seed<EmailMessage>(Emails, [], ct);
        await Seed<EmailMessage>(Retry, [], ct);
    }
}
