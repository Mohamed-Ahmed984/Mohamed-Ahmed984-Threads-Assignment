using System.Text.Json.Serialization;
namespace Shared.Storage;

static class DataFiles
{
    public static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Data");
    public const string Customers = "customers.json", Products = "products.json",
        Coupons = "coupons.json", Incoming = "incoming_orders.json", Orders = "orders.json",
        Payments = "payments.json", Emails = "emails.json", Retry = "email_retry.json";
}

static class JsonFileStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };
    static readonly ConcurrentDictionary<string, SemaphoreSlim> gates = new();
    static SemaphoreSlim Gate(string file) => gates.GetOrAdd(file, _ => new SemaphoreSlim(1, 1));
    static List<T> Parse<T>(string file, string json)
    {
        try { return JsonSerializer.Deserialize<List<T>>(json, Options) ?? throw new JsonException(); }
        catch (JsonException) { throw new DataFileCorruptedException($"Invalid JSON in {file}"); }
    }

    public static async Task<List<T>> ReadAsync<T>(string file, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string path = Path.Combine(Root, file);
        return File.Exists(path) ? Parse<T>(file, await File.ReadAllTextAsync(path, ct)) : [];
    }

    public static Task UpdateAsync<T>(string file, Action<List<T>> edit, CancellationToken ct) => UpdateAsync(file, edit, false, ct);

    public static async Task UpdateAsync<T>(string file, Action<List<T>> edit, bool commit, CancellationToken ct)
    {
        var gate = Gate(file);
        await gate.WaitAsync(ct);
        string path = Path.Combine(Root, file);
        try
        {
            var rows = await ReadAsync<T>(file, ct);
            edit(rows);
            await File.WriteAllTextAsync(path + ".tmp", JsonSerializer.Serialize(rows, Options), ct);
            if (commit) await Delay.Step(file + " -> Commit", 200, ct);
            ct.ThrowIfCancellationRequested();
            File.Move(path + ".tmp", path, true);
        }
        finally { gate.Release(); }
    }

    public static List<T> Read<T>(string file)
    {
        var path = Path.Combine(Root, file);
        return File.Exists(path) ? Parse<T>(file, File.ReadAllText(path)) : [];
    }

    public static void Update<T>(string file, Action<List<T>> edit, CancellationToken ct)
    {
        var gate = Gate(file);
        gate.Wait(ct);
        try
        {
            var rows = Read<T>(file);
            edit(rows);
            var path = Path.Combine(Root, file);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(rows, Options));
            ct.ThrowIfCancellationRequested();
            File.Move(path + ".tmp", path, true);
        }
        finally { gate.Release(); }
    }
}
