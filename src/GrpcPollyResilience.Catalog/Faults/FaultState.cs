using System.Collections.Concurrent;

namespace GrpcPollyResilience.Catalog.Faults;

/// <summary>
/// Lab hata enjeksiyon durumu (global + method bazlı fail sayacı).
/// </summary>
public sealed class FaultState
{
    private readonly ConcurrentDictionary<string, int> _failCounters = new(StringComparer.OrdinalIgnoreCase);

    public string Mode { get; set; } = "none";
    public int DelayMs { get; set; }
    public int FailCount { get; set; }

    public int IncrementFailCounter(string key) =>
        _failCounters.AddOrUpdate(key, 1, static (_, current) => current + 1);

    public int GetFailCounter(string key) =>
        _failCounters.TryGetValue(key, out var n) ? n : 0;

    public void ResetCounters() => _failCounters.Clear();

    public void Reset()
    {
        Mode = "none";
        DelayMs = 0;
        FailCount = 0;
        ResetCounters();
    }

    public object Snapshot() => new
    {
        mode = Mode,
        delayMs = DelayMs,
        failCount = FailCount,
        counters = _failCounters.ToDictionary(k => k.Key, v => v.Value, StringComparer.OrdinalIgnoreCase)
    };
}
