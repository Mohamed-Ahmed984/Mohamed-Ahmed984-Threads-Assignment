namespace Phase3;

class FireDemo(OrderRepository _orderRepository, IEmailService _emailService)
{
    public async Task ProcessOrderAsync(Order order, Customer customer, CancellationToken ct)
    {
        await _orderRepository.SaveAsync(order, ct);
#pragma warning disable CS4014
        _emailService.SendConfirmationAsync(order, customer, ct);
#pragma warning restore CS4014
        Console.WriteLine("Order processing finished");
    }

    public async Task FixedAsync(Order order, Customer customer, CancellationToken ct)
    {
        await _orderRepository.SaveAsync(order, ct);
        await _emailService.SendConfirmationAsync(order, customer, ct);
        Console.WriteLine("Order processing finished");
    }

    class ObservedMail(IEmailService service) : IEmailService
    {
        public Task Last { get; private set; } = Task.CompletedTask;
        public Task SendConfirmationAsync(Order o, Customer c, CancellationToken ct) =>
            Last = service.SendConfirmationAsync(o, c, ct);
    }

    public static async Task RunAsync(CancellationToken ct)
    {
        var c = await new CustomerService().GetCustomerAsync(1, ct);
        foreach (bool fail in new[] { false, true })
        {
            var mail = new ObservedMail(new EmailService(fail ? new() { [101] = 2 } : new()));
            var demo = new FireDemo(new OrderRepository(), mail);
            var o = new Order { Id = 101, CustomerId = c.Id };
            Log.Info($"Broken demo fail={fail}");
            await demo.ProcessOrderAsync(o, c, ct);
            Log.Info("Email at return: " + mail.Last.Status);
            try { await mail.Last; }
            catch (SmtpUnavailableException e) { Log.Error("Observer caught late error: " + e.Message); }
            Log.Info($"Fixed demo fail={fail}");
            try { await demo.FixedAsync(o, c, ct); }
            catch (SmtpUnavailableException e) { Log.Error("Caller caught: " + e.Message); }
        }
    }
}
