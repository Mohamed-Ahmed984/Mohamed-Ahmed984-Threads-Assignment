using System.Diagnostics;

namespace InvoiceExport;

public sealed class InvoiceExportService
{
    readonly OrderDatabase _db;
    readonly CustomerFileStore _customers;
    readonly InvoiceFileWriter _invoices;

    public InvoiceExportService(OrderDatabase db, CustomerFileStore customers, InvoiceFileWriter invoices)
    {
        _db = db;
        _customers = customers;
        _invoices = invoices;
    }

    public async Task ExportAllPendingAsync()
    {
        var watch = Stopwatch.StartNew();
        var tasks = new List<Task>();
        foreach (var order in await _db.GetPendingOrdersAsync())
            tasks.Add(ExportAsync(order.Id));

        foreach (var task in tasks)
            await task;

        Console.WriteLine($"Export finished in {watch.Elapsed.TotalSeconds:F1} s");
    }

    private async Task ExportAsync(int id)
    {
        var order = await _db.GetOrderByIdAsync(id)
            ?? throw new InvalidOperationException($"Order {id} missing");
        var customer = await _customers.ReadProfileAsync(order.CustomerId);
        var path = await _invoices.WriteInvoiceAsync(order, customer);
        Console.WriteLine($"Wrote {path}");
    }
}
