namespace Phase3;

class OrderProcessor(CustomerService customers, InventoryService stock, PricingService pricing,
    IPaymentGateway payments, OrderRepository orders, IEmailService emails)
{
    async Task SendConfirmationWithRetryAsync(Order o, Customer customer, CancellationToken ct)
    {
        for (int attempt = 1; attempt <= 4; attempt++)
        {
            try
            {
                await emails.SendConfirmationAsync(o, customer, ct);
                return;
            }
            catch (SmtpUnavailableException e)
            {
                Log.Error($"Order #{o.Id} email attempt {attempt}: {e.Message}");
                if (attempt < 4) await Task.Delay(500 << (attempt - 1), ct);
                else
                {
                    var message = EmailService.Message(o, customer, attempt);
                    message.LastError = e.Message;
                    await JsonFileStore.UpdateAsync<EmailMessage>(Retry, rows => rows.Add(message), ct);
                    Log.Error($"Email for Order #{o.Id} queued for retry later");
                }
            }
        }
    }

    public async Task<bool> ProcessOrderAsync(Order o, CancellationToken ct)
    {
        bool held = false;
        int step = 1;
        var sw = Stopwatch.StartNew();
        void Report(string action)
        {
            Log.Info($"Order #{o.Id} -> Step {step}/6 {action} in {sw.ElapsedMilliseconds} ms");
            sw.Restart();
            step++;
        }

        async Task<bool> Stop(OrderStatus status, string reason, CancellationToken cleanup)
        {
            Report(reason);
            if (held)
            {
                await stock.ReleaseStockAsync(o, cleanup);
                held = false;
            }
            o.Status = status;
            o.FailureReason = reason;
            await orders.SaveAsync(o, cleanup);
            return false;
        }

        try
        {
            var c = await customers.GetCustomerAsync(o.CustomerId, ct);
            if (!c.IsActive) return await Stop(OrderStatus.Rejected, "Customer is inactive", ct);
            Report("Customer " + c.Name);
            held = await stock.ReserveStockAsync(o, ct);
            if (!held) return await Stop(OrderStatus.Rejected, o.FailureReason!, ct);
            Report("Reserved");
            await pricing.CalculateTotalAsync(o, ct);
            Report($"Total {o.TotalAmount:F2}");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(3000);
            PaymentResult result;
            try { result = await payments.ProcessPaymentAsync(o.Id, o.TotalAmount, timeout.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return await Stop(OrderStatus.PaymentFailed, "Payment gateway timeout (3s)", ct);
            }
            if (!result.Success) return await Stop(OrderStatus.PaymentFailed, result.Message!, ct);
            o.TransactionId = result.TransactionId;
            Report($"Payment OK ({o.TransactionId})");
            o.Status = OrderStatus.Completed;
            await orders.SaveAsync(o, ct);
            Report("Saved");
            await SendConfirmationWithRetryAsync(o, c, ct);
            Report("Email handled");
            return true;
        }
        catch (Exception e) when (e is OperationCanceledException or DatabaseWriteException
            or CustomerNotFoundException or InvalidCouponException)
        {
            // Compensation must finish even when the run token has been cancelled.
            if (o.TransactionId != null)
                await payments.RefundAsync(o.TransactionId, CancellationToken.None);
            if (ct.IsCancellationRequested)
                return await Stop(OrderStatus.Pending, "Cancelled", CancellationToken.None);
            if (e is DatabaseWriteException)
                return await Stop(OrderStatus.Failed, $"Database save failed after payment; payment {o.TransactionId} refunded", CancellationToken.None);
            return await Stop(OrderStatus.Rejected, e.Message, CancellationToken.None);
        }
    }
}
