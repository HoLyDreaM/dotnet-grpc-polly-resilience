using Grpc.Core;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace GrpcPollyResilience.OrdersApi.Resilience;

public static class GrpcPipelineNames
{
    public const string Read = "grpc-read";
    public const string Mutate = "grpc-mutate";
}

/// <summary>
/// Polly v8 gRPC pipeline fabrikası.
/// Sıra (dış → iç): Total Timeout → [Retry] → Circuit Breaker → Attempt Timeout → çağrı
/// </summary>
public static class GrpcResilience
{
    public static bool IsRetryable(Exception exception)
    {
        if (exception is OperationCanceledException)
            return false;

        if (exception is RpcException rpc)
        {
            return rpc.StatusCode switch
            {
                StatusCode.Unavailable => true,
                StatusCode.ResourceExhausted => true,
                StatusCode.NotFound => false,
                StatusCode.InvalidArgument => false,
                StatusCode.AlreadyExists => false,
                StatusCode.FailedPrecondition => false,
                StatusCode.Cancelled => false,
                StatusCode.DeadlineExceeded => false,
                _ => false
            };
        }

        // Attempt timeout Polly TimeoutRejectedException → retry edilebilir (geçici)
        if (exception is TimeoutRejectedException)
            return true;

        return false;
    }

    public static ResiliencePipeline BuildReadPipeline(ResilienceMetrics metrics, Action<string>? log = null)
    {
        return new ResiliencePipelineBuilder()
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromSeconds(5),
                Name = "total-timeout"
            })
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 2,
                Delay = TimeSpan.FromMilliseconds(200),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(ex => IsRetryable(ex)),
                OnRetry = args =>
                {
                    metrics.RecordRetry();
                    log?.Invoke($"retry attempt={args.AttemptNumber + 1} delay={args.RetryDelay.TotalMilliseconds:0}ms ex={args.Outcome.Exception?.GetType().Name}");
                    return ValueTask.CompletedTask;
                }
            })
            .AddCircuitBreaker(CreateCircuitOptions(metrics, log))
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromSeconds(1),
                Name = "attempt-timeout"
            })
            .Build();
    }

    public static ResiliencePipeline BuildMutatePipeline(ResilienceMetrics metrics, Action<string>? log = null)
    {
        // Retry YOK — attempt timeout + CB + outer timeout
        return new ResiliencePipelineBuilder()
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromSeconds(5),
                Name = "total-timeout"
            })
            .AddCircuitBreaker(CreateCircuitOptions(metrics, log))
            .AddTimeout(new TimeoutStrategyOptions
            {
                Timeout = TimeSpan.FromSeconds(1),
                Name = "attempt-timeout"
            })
            .Build();
    }

    private static CircuitBreakerStrategyOptions CreateCircuitOptions(ResilienceMetrics metrics, Action<string>? log)
    {
        return new CircuitBreakerStrategyOptions
        {
            FailureRatio = 1.0,
            SamplingDuration = TimeSpan.FromSeconds(30),
            MinimumThroughput = 5,
            BreakDuration = TimeSpan.FromSeconds(15),
            ShouldHandle = new PredicateBuilder().Handle<Exception>(ex =>
                IsRetryable(ex) || ex is RpcException { StatusCode: StatusCode.Internal }),
            OnOpened = args =>
            {
                metrics.RecordCircuitBreak();
                log?.Invoke($"circuit OPEN for {args.BreakDuration.TotalSeconds:0}s");
                return ValueTask.CompletedTask;
            },
            OnClosed = _ =>
            {
                log?.Invoke("circuit CLOSED");
                return ValueTask.CompletedTask;
            },
            OnHalfOpened = _ =>
            {
                log?.Invoke("circuit HALF-OPEN");
                return ValueTask.CompletedTask;
            }
        };
    }
}
