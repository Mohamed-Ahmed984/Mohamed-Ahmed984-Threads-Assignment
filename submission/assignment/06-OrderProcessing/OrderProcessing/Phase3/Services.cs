global using Phase2;
global using Phase3;
namespace Phase3;

class CustomerService
{
    public async Task<Customer> GetCustomerAsync(int id, CancellationToken ct) =>
        await new CustomerRepository().GetByIdAsync(id, ct)
        ?? throw new CustomerNotFoundException($"Customer #{id} not found");
}

class InventoryService
{
    public async Task<bool> ReserveStockAsync(Order o, CancellationToken ct)
    {
        await Delay.Write("Reserve basket", ct);
        bool reserved = false;
        await JsonFileStore.UpdateAsync<Product>(Products, rows =>
        {
            foreach (var group in o.Items.GroupBy(i => i.ProductId))
            {
                var p = rows.Single(x => x.Id == group.Key);
                if (p.StockQuantity < group.Sum(i => i.Quantity))
                {
                    o.FailureReason = $"Insufficient stock for '{p.Name}'";
                    return;
                }
            }
            foreach (var i in o.Items) rows.Single(x => x.Id == i.ProductId).StockQuantity -= i.Quantity;
            reserved = true;
        }, true, ct);
        return reserved;
    }

    public async Task ReleaseStockAsync(Order o, CancellationToken ct)
    {
        await Delay.Write("Release basket", ct);
        await JsonFileStore.UpdateAsync<Product>(Products, rows =>
        {
            foreach (var i in o.Items) rows.Single(x => x.Id == i.ProductId).StockQuantity += i.Quantity;
        }, true, ct);
    }
}

interface IPaymentGateway
{
    Task<PaymentResult> ProcessPaymentAsync(int orderId, decimal amount, CancellationToken ct);
    Task RefundAsync(string transactionId, CancellationToken ct);
}

class PaymentGateway(int[] timeoutOrderIds, int[] declineOrderIds) : IPaymentGateway
{
    public async Task<PaymentResult> ProcessPaymentAsync(int orderId, decimal amount, CancellationToken ct)
    {
        await Delay.Step("Authorize", 800, ct);
        await Delay.Step("Fraud check", 500, ct);
        bool declined = declineOrderIds.Contains(orderId);
        if (!declined) await Delay.Step("Capture", timeoutOrderIds.Contains(orderId) ? 5000 : 700, ct);
        var payment = new PaymentTransaction
        {
            OrderId = orderId, Amount = amount, CreatedAt = DateTime.Now,
            TransactionId = declined ? null : "TXN-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            Status = declined ? PaymentStatus.Declined : PaymentStatus.Captured
        };
        await JsonFileStore.UpdateAsync<PaymentTransaction>(Payments, rows => rows.Add(payment), ct);
        return new PaymentResult { Success = !declined, TransactionId = payment.TransactionId,
            Status = payment.Status, Message = declined ? "Card declined by issuer" : null };
    }

    public async Task RefundAsync(string transactionId, CancellationToken ct)
    {
        await Delay.Api("Refund", ct);
        await JsonFileStore.UpdateAsync<PaymentTransaction>(Payments,
            rows => rows.Single(p => p.TransactionId == transactionId).Status = PaymentStatus.Refunded, ct);
    }
}

interface IEmailService
{
    Task SendConfirmationAsync(Order order, Customer customer, CancellationToken ct);
}

class EmailService(Dictionary<int,int> failAttempts) : IEmailService
{
    readonly ConcurrentDictionary<int,int> attempts = new();
    public static EmailMessage Message(Order order, Customer customer, int count) => new()
    {
        Id = Guid.NewGuid(), OrderId = order.Id, To = customer.Email, Attempts = count,
        Subject = $"Order #{order.Id} confirmed", Body = $"Total: {order.TotalAmount:F2}", SentAt = DateTime.Now
    };

    public async Task SendConfirmationAsync(Order order, Customer customer, CancellationToken ct)
    {
        await Delay.Step("Render", 200, ct);
        await Delay.Step("Connect SMTP", 300, ct);
        await Delay.Step("Send", 500, ct);
        int n = attempts.AddOrUpdate(order.Id, 1, (_, old) => old + 1);
        if (n <= failAttempts.GetValueOrDefault(order.Id))
            throw new SmtpUnavailableException("SMTP unavailable");
        await JsonFileStore.UpdateAsync<EmailMessage>(Emails, rows => rows.Add(Message(order, customer, n)), ct);
        Log.Success($"Email sent for #{order.Id} on attempt {n}");
    }
}
