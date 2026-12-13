global using Shared.Models;
global using Shared.Storage;
global using Shared.Logging;
global using Shared.Exceptions;
global using System.Diagnostics;
global using System.Text.Json;
global using System.Collections.Concurrent;
global using Phase1;
global using static Shared.Storage.DataFiles;
namespace Shared.Logging;

static class Log
{
    static readonly object gate = new();
    static readonly HashSet<int> threads = [];
    public static void Start() { lock (gate) threads.Clear(); }
    public static void Stats(string label, Stopwatch sw) =>
        Info($"{label}: {sw.Elapsed.TotalSeconds:F3} s | distinct threads={threads.Count}, pool={ThreadPool.ThreadCount}");
    public static void Info(string s) => Write(s, ConsoleColor.Gray);
    public static void Error(string s) => Write(s, ConsoleColor.Red);
    public static void Success(string s) => Write(s, ConsoleColor.Green);
    static void Write(string s, ConsoleColor color)
    {
        lock (gate)
        {
            var id = Environment.CurrentManagedThreadId;
            threads.Add(id);
            Console.ForegroundColor = color;
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] [Thread {id}] {s}");
            Console.ResetColor();
        }
    }
}

static class Delay
{
    public static Task Step(string name, int ms, CancellationToken ct)
    {
        Log.Info($"{name} ({ms} ms)");
        return Task.Delay(ms, ct);
    }

    public static async Task Query(string name, CancellationToken ct)
    {
        await Step(name + " -> Opening connection", 200, ct);
        await Step(name + " -> Executing query", Random.Shared.Next(300, 601), ct);
    }

    public static async Task Write(string name, CancellationToken ct)
    {
        await Step(name + " -> Open", 200, ct);
        await Step(name + " -> Begin transaction", 100, ct);
        await Step(name + " -> Update", 400, ct);
    }

    public static async Task Api(string name, CancellationToken ct)
    {
        await Step(name + " -> Handshake", 150, ct);
        await Response(name, ct);
    }

    public static async Task Response(string name, CancellationToken ct)
    {
        await Step(name + " -> Send", 300, ct);
        await Step(name + " -> Response", Random.Shared.Next(500, 1501), ct);
    }

    public static void Sleep(string label, CancellationToken ct, params int[] steps)
    {
        foreach (var ms in steps)
        {
            Log.Info($"{label} ({ms} ms)");
            for (int left = ms; left > 0; left -= 50)
            {
                ct.ThrowIfCancellationRequested();
                Thread.Sleep(Math.Min(left, 50));
            }
        }
    }
}
