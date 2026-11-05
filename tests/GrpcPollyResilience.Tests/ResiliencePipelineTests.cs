using Grpc.Core;
using GrpcPollyResilience.OrdersApi.Resilience;
using Polly.CircuitBreaker;

namespace GrpcPollyResilience.Tests;

public sealed class ResiliencePipelineTests
{
    [Fact]
    public async Task Read_HappyPath_SucceedsOnce()
    {
        var metrics = new ResilienceMetrics();
        var pipeline = GrpcResilience.BuildReadPipeline(metrics);
        var attempts = 0;

        var result = await pipeline.ExecuteAsync(_ =>
        {
            attempts++;
            return ValueTask.FromResult(42);
        });

        Assert.Equal(42, result);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task Read_Retries_AfterTransientUnavailable()
    {
        var metrics = new ResilienceMetrics();
        var pipeline = GrpcResilience.BuildReadPipeline(metrics);
        var attempts = 0;

        var result = await pipeline.ExecuteAsync(_ =>
        {
            attempts++;
            if (attempts < 3)
                throw new RpcException(new Status(StatusCode.Unavailable, "transient"));
            return ValueTask.FromResult("ok");
        });

        Assert.Equal("ok", result);
        Assert.Equal(3, attempts); // 1 + 2 retry
        Assert.Equal(2, metrics.Snapshot().Retries);
    }


    [Fact]
    public async Task Read_DoesNotRetry_NotFound()
    {
        var metrics = new ResilienceMetrics();
        var pipeline = GrpcResilience.BuildReadPipeline(metrics);
        var attempts = 0;

        var ex = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await pipeline.ExecuteAsync(_ =>
            {
                attempts++;
                throw new RpcException(new Status(StatusCode.NotFound, "missing"));
            });
        });

        Assert.Equal(StatusCode.NotFound, ex.StatusCode);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task CircuitOpen_FastFails_WithoutInvokingCallback()
    {
        // Mutate pipeline: retry yok → her Execute = 1 CB örneği (MinimumThroughput=5).
        var metrics = new ResilienceMetrics();
        var pipeline = GrpcResilience.BuildMutatePipeline(metrics);
        var attempts = 0;

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<RpcException>(async () =>
            {
                await pipeline.ExecuteAsync(_ =>
                {
                    attempts++;
                    throw new RpcException(new Status(StatusCode.Unavailable, "down"));
                });
            });
        }

        Assert.Equal(5, attempts);

        var broken = await Assert.ThrowsAsync<BrokenCircuitException>(async () =>
        {
            await pipeline.ExecuteAsync(_ =>
            {
                attempts++;
                return ValueTask.FromResult(0);
            });
        });

        Assert.NotNull(broken);
        Assert.Equal(5, attempts); // circuit açıkken callback çalışmaz
        Assert.True(metrics.Snapshot().CircuitBreaks >= 1);
    }


    [Fact]
    public async Task Mutate_NoBlindRetry_OnUnavailable()
    {
        var metrics = new ResilienceMetrics();
        var pipeline = GrpcResilience.BuildMutatePipeline(metrics);
        var attempts = 0;

        await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await pipeline.ExecuteAsync(_ =>
            {
                attempts++;
                throw new RpcException(new Status(StatusCode.Unavailable, "transient"));
            });
        });

        Assert.Equal(1, attempts);
        Assert.Equal(0, metrics.Snapshot().Retries);
    }

    [Fact]
    public async Task Read_Cancellation_DoesNotRetry()
    {
        var metrics = new ResilienceMetrics();
        var pipeline = GrpcResilience.BuildReadPipeline(metrics);
        var attempts = 0;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await pipeline.ExecuteAsync(async ct =>
            {
                attempts++;
                ct.ThrowIfCancellationRequested();
                await Task.Yield();
                throw new RpcException(new Status(StatusCode.Unavailable, "should-not-retry"));
            }, cts.Token);
        });

        Assert.True(attempts <= 1);
        Assert.Equal(0, metrics.Snapshot().Retries);
    }


    [Theory]
    [InlineData(StatusCode.Unavailable, true)]
    [InlineData(StatusCode.ResourceExhausted, true)]
    [InlineData(StatusCode.NotFound, false)]
    [InlineData(StatusCode.InvalidArgument, false)]
    [InlineData(StatusCode.AlreadyExists, false)]
    [InlineData(StatusCode.FailedPrecondition, false)]
    [InlineData(StatusCode.Cancelled, false)]
    [InlineData(StatusCode.DeadlineExceeded, false)]
    public void IsRetryable_MatchesContract(StatusCode code, bool expected)
    {
        var ex = new RpcException(new Status(code, "test"));
        Assert.Equal(expected, GrpcResilience.IsRetryable(ex));
    }
}
