using System.Collections.Concurrent;
using System.Diagnostics;

namespace GrpcPollyResilience.OrdersApi.Resilience;

/// <summary>
/// Basit lab metrikleri: retry, circuit, süre.
/// </summary>
public sealed class ResilienceMetrics
{
    private long _retries;
    private long _circuitBreaks;
    private long _circuitRejected;
    private long _calls;
    private long _failures;
    private readonly ConcurrentQueue<long> _durationsMs = new();

    public void RecordRetry() => Interlocked.Increment(ref _retries);
    public void RecordCircuitBreak() => Interlocked.Increment(ref _circuitBreaks);
    public void RecordCircuitRejected() => Interlocked.Increment(ref _circuitRejected);
    public void RecordFailure() => Interlocked.Increment(ref _failures);

    public void RecordCall(long durationMs)
    {
        Interlocked.Increment(ref _calls);
        _durationsMs.Enqueue(durationMs);
        while (_durationsMs.Count > 500)
            _durationsMs.TryDequeue(out _);
    }

    public MetricsSnapshot Snapshot()
    {
        var durations = _durationsMs.ToArray();
        Array.Sort(durations);

        return new MetricsSnapshot(
            Calls: Interlocked.Read(ref _calls),
            Failures: Interlocked.Read(ref _failures),
            Retries: Interlocked.Read(ref _retries),
            CircuitBreaks: Interlocked.Read(ref _circuitBreaks),
            CircuitRejected: Interlocked.Read(ref _circuitRejected),
            DurationP50Ms: Percentile(durations, 0.50),
            DurationP95Ms: Percentile(durations, 0.95),
            DurationP99Ms: Percentile(durations, 0.99),
            DurationSamples: durations.Length);
    }


    public void Reset()
    {
        Interlocked.Exchange(ref _retries, 0);
        Interlocked.Exchange(ref _circuitBreaks, 0);
        Interlocked.Exchange(ref _circuitRejected, 0);
        Interlocked.Exchange(ref _calls, 0);
        Interlocked.Exchange(ref _failures, 0);
        while (_durationsMs.TryDequeue(out _)) { }
    }

    private static long Percentile(long[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        var index = (int)Math.Ceiling(p * sorted.Length) - 1;
        index = Math.Clamp(index, 0, sorted.Length - 1);
        return sorted[index];
    }
}

public sealed record MetricsSnapshot(
    long Calls,
    long Failures,
    long Retries,
    long CircuitBreaks,
    long CircuitRejected,
    long DurationP50Ms,
    long DurationP95Ms,
    long DurationP99Ms,
    int DurationSamples);


public readonly struct TimedScope : IDisposable
{
    private readonly ResilienceMetrics _metrics;
    private readonly Stopwatch _sw;

    public TimedScope(ResilienceMetrics metrics)
    {
        _metrics = metrics;
        _sw = Stopwatch.StartNew();
    }

    public void Dispose()
    {
        _sw.Stop();
        _metrics.RecordCall(_sw.ElapsedMilliseconds);
    }
}
