namespace Phase4;

class CustomerDashboard
{
    public required Customer Customer { get; set; }
    public List<Order> Orders { get; set; } = [];
    public List<PaymentTransaction> Payments { get; set; } = [];
    public List<EmailMessage> Emails { get; set; } = [];
}

class CustomerDashboardService(int[] failPaymentsForCustomerIds)
{
    public async Task<CustomerDashboard> LoadAsync(int customerId, CancellationToken ct)
    {
        Customer? customer = null;
        List<Order> orders = [];
        List<PaymentTransaction> payments = [];
        List<EmailMessage> emails = [];

        async Task Profile(CancellationToken token) =>
            customer = await new CustomerService().GetCustomerAsync(customerId, token);
        async Task History(CancellationToken token) =>
            orders = (await new OrderRepository().GetAllAsync(token)).FindAll(o => o.CustomerId == customerId);
        async Task Charges(CancellationToken token)
        {
            await Delay.Query("Payments", token);
            if (failPaymentsForCustomerIds.Contains(customerId)) throw new TimeoutException("Payments store timeout");
            payments = await JsonFileStore.ReadAsync<PaymentTransaction>(Payments, token);
        }
        async Task Mail(CancellationToken token)
        {
            await Delay.Query("Emails", token);
            emails = await JsonFileStore.ReadAsync<EmailMessage>(Emails, token);
        }
        var all = Task.WhenAll(Profile(ct), History(ct), Charges(ct), Mail(ct));
        try { await all; }
        catch when (all.Exception != null) { throw all.Exception.Flatten(); }
        var ids = orders.Select(o => o.Id).ToHashSet();
        return new CustomerDashboard
        {
            Customer = customer!, Orders = orders,
            Payments = payments.FindAll(p => ids.Contains(p.OrderId)),
            Emails = emails.FindAll(e => ids.Contains(e.OrderId))
        };
    }
}
