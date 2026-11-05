using Microsoft.Extensions.Logging;
using Polly;
using Polly.Registry;

namespace GrpcPollyResilience.OrdersApi.Resilience;

public static class ResiliencePipelineRegistryExtensions
{
    public static IServiceCollection AddGrpcResiliencePipelines(this IServiceCollection services)
    {
        services.AddSingleton<ResilienceMetrics>();
        services.AddResiliencePipeline(GrpcPipelineNames.Read, (builder, context) =>
        {
            var metrics = context.ServiceProvider.GetRequiredService<ResilienceMetrics>();
            var logger = context.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("GrpcResilience.Read");

            // Registry builder üzerine stratejileri ekle (aynı sıra)
            builder
                .AddTimeout(new Polly.Timeout.TimeoutStrategyOptions
                {
                    Timeout = TimeSpan.FromSeconds(5),
                    Name = "total-timeout"
                })
                .AddRetry(new Polly.Retry.RetryStrategyOptions
                {
                    MaxRetryAttempts = 2,
                    Delay = TimeSpan.FromMilliseconds(200),
                    BackoffType = Polly.DelayBackoffType.Exponential,
                    UseJitter = true,
                    ShouldHandle = new PredicateBuilder().Handle<Exception>(GrpcResilience.IsRetryable),
                    OnRetry = args =>
                    {
                        metrics.RecordRetry();
                        logger.LogWarning(
                            "gRPC read retry attempt={Attempt} delay={Delay}ms ex={Ex}",
                            args.AttemptNumber + 1,
                            args.RetryDelay.TotalMilliseconds,
                            args.Outcome.Exception?.GetType().Name);
                        return ValueTask.CompletedTask;
                    }
                })
                .AddCircuitBreaker(new Polly.CircuitBreaker.CircuitBreakerStrategyOptions
                {
                    FailureRatio = 1.0,
                    SamplingDuration = TimeSpan.FromSeconds(30),
                    MinimumThroughput = 5,
                    BreakDuration = TimeSpan.FromSeconds(15),
                    ShouldHandle = new PredicateBuilder().Handle<Exception>(ex =>
                        GrpcResilience.IsRetryable(ex) ||
                        ex is Grpc.Core.RpcException { StatusCode: Grpc.Core.StatusCode.Internal }),
                    OnOpened = args =>
                    {
                        metrics.RecordCircuitBreak();
                        logger.LogError("gRPC read circuit OPEN break={Break}s", args.BreakDuration.TotalSeconds);
                        return ValueTask.CompletedTask;
                    }
                })
                .AddTimeout(new Polly.Timeout.TimeoutStrategyOptions
                {
                    Timeout = TimeSpan.FromSeconds(1),
                    Name = "attempt-timeout"
                });
        });

        services.AddResiliencePipeline(GrpcPipelineNames.Mutate, (builder, context) =>
        {
            var metrics = context.ServiceProvider.GetRequiredService<ResilienceMetrics>();
            var logger = context.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger("GrpcResilience.Mutate");

            builder
                .AddTimeout(new Polly.Timeout.TimeoutStrategyOptions
                {
                    Timeout = TimeSpan.FromSeconds(5),
                    Name = "total-timeout"
                })
                .AddCircuitBreaker(new Polly.CircuitBreaker.CircuitBreakerStrategyOptions
                {
                    FailureRatio = 1.0,
                    SamplingDuration = TimeSpan.FromSeconds(30),
                    MinimumThroughput = 5,
                    BreakDuration = TimeSpan.FromSeconds(15),
                    ShouldHandle = new PredicateBuilder().Handle<Exception>(ex =>
                        GrpcResilience.IsRetryable(ex) ||
                        ex is Grpc.Core.RpcException { StatusCode: Grpc.Core.StatusCode.Internal }),
                    OnOpened = args =>
                    {
                        metrics.RecordCircuitBreak();
                        logger.LogError("gRPC mutate circuit OPEN break={Break}s", args.BreakDuration.TotalSeconds);
                        return ValueTask.CompletedTask;
                    }
                })
                .AddTimeout(new Polly.Timeout.TimeoutStrategyOptions
                {
                    Timeout = TimeSpan.FromSeconds(1),
                    Name = "attempt-timeout"
                });
        });

        return services;
    }
}
