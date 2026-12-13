namespace Phase4;

interface IShippingCarrier
{
    Task<decimal> GetQuoteAsync(Order order, CancellationToken ct);
}

abstract class Carrier(int min, int max, decimal factor, int[] failForOrderIds) : IShippingCarrier
{
    protected virtual bool Unavailable(int id) => false;
    public async Task<decimal> GetQuoteAsync(Order order, CancellationToken ct)
    {
        var name = GetType().Name;
        try
        {
            await Delay.Step(name + " handshake", 150, ct);
            await Delay.Step(name + " quote", Random.Shared.Next(min, max + 1), ct);
            if (failForOrderIds.Contains(order.Id) || Unavailable(order.Id))
                throw new ShippingProviderUnavailableException(name + " unavailable");
            var products = await JsonFileStore.ReadAsync<Product>(Products, ct);
            var subtotal = order.Items.Sum(i => i.Quantity * products.Single(p => p.Id == i.ProductId).Price);
            return subtotal >= 1000 ? 0 : PricingService.Money(PricingService.Shipping(order, products) * factor);
        }
        catch (OperationCanceledException) { Log.Info($"[{name}] cancelled"); throw; }
    }
}

class FastShip(params int[] failForOrderIds) : Carrier(500, 1500, 1m, failForOrderIds);
class NileCourier(params int[] failForOrderIds) : Carrier(800, 1200, 1.10m, failForOrderIds);
class CairoExpress(params int[] failForOrderIds) : Carrier(300, 2000, .95m, failForOrderIds)
{
    protected override bool Unavailable(int id) => id % 2 == 0;
}
record ShippingQuote(string Carrier, decimal Price, long ElapsedMs);

class ShippingQuoteService(params IShippingCarrier[] carriers)
{
    public async Task<ShippingQuote> GetFastestQuoteAsync(Order order, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(1200);
        var tasks = carriers.ToDictionary(c => c.GetQuoteAsync(order, limit.Token), c => c.GetType().Name);
        try
        {
            await foreach (var task in Task.WhenEach(tasks.Keys))
            {
                try
                {
                    var value = await task;
                    ct.ThrowIfCancellationRequested();
                    return new ShippingQuote(tasks[task], value, sw.ElapsedMilliseconds);
                }
                catch (ShippingProviderUnavailableException e) { Log.Error(e.Message); }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    return new ShippingQuote("Flat rate", 25m, sw.ElapsedMilliseconds);
                }
            }
            throw new ShippingProviderUnavailableException("All carriers failed");
        }
        finally
        {
            limit.Cancel();
            try { await Task.WhenAll(tasks.Keys); }
            catch (Exception e) when (e is OperationCanceledException or ShippingProviderUnavailableException) { }
            ct.ThrowIfCancellationRequested();
        }
    }
}
