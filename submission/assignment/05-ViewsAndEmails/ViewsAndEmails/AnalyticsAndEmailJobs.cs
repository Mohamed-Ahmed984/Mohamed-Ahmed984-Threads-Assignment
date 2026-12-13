using System.Collections.Concurrent;

namespace ViewsAndEmails;

public sealed class AnalyticsAndEmailJobs
{
    public readonly ConcurrentDictionary<string, int> Views = new();
    public readonly BlockingCollection<string> EmailJobs = new();
    public readonly ConcurrentQueue<string> SentEmails = new();

    public void RecordView(string product) =>
        Views.AddOrUpdate(product, 1, (_, count) => count + 1);

    public void PlaceOrder(int orderId) => EmailJobs.Add($"Email: order {orderId}");

    public void EmailWorker()
    {
        foreach (var job in EmailJobs.GetConsumingEnumerable())
            SentEmails.Enqueue(job);
    }
}
