using Grpc.Core;
using GrpcPollyResilience.Contracts;
using GrpcPollyResilience.OrdersApi.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Registry;

namespace GrpcPollyResilience.OrdersApi.Services;

public sealed class CatalogClientService
{
    private readonly CatalogService.CatalogServiceClient _client;
    private readonly ResiliencePipelineProvider<string> _pipelines;
    private readonly ResilienceMetrics _metrics;
    private readonly ILogger<CatalogClientService> _logger;
    private readonly TimeSpan _deadline = TimeSpan.FromSeconds(4);

    public CatalogClientService(
        CatalogService.CatalogServiceClient client,
        ResiliencePipelineProvider<string> pipelines,
        ResilienceMetrics metrics,
        ILogger<CatalogClientService> logger)
    {
        _client = client;
        _pipelines = pipelines;
        _metrics = metrics;
        _logger = logger;
    }

    public async Task<Product> GetProductAsync(
        string productId,
        FaultHeaders? fault,
        CancellationToken cancellationToken)
    {
        var pipeline = _pipelines.GetPipeline(GrpcPipelineNames.Read);
        using var scope = new TimedScope(_metrics);

        try
        {
            return await pipeline.ExecuteAsync(async ct =>
            {
                using var callCts = CancellationTokenSource.CreateLinkedTokenSource(ct, cancellationToken);
                var headers = BuildHeaders(fault);
                var options = new CallOptions(headers: headers, deadline: DateTime.UtcNow.Add(_deadline), cancellationToken: callCts.Token);
                return await _client.GetProductAsync(new GetProductRequest { ProductId = productId }, options)
                    .ResponseAsync
                    .ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (BrokenCircuitException)
        {
            _metrics.RecordCircuitRejected();
            _metrics.RecordFailure();
            throw;
        }
        catch (Exception)
        {
            _metrics.RecordFailure();
            throw;
        }
    }

    public async Task<ListProductsResponse> ListProductsAsync(
        FaultHeaders? fault,
        CancellationToken cancellationToken)
    {
        var pipeline = _pipelines.GetPipeline(GrpcPipelineNames.Read);
        using var scope = new TimedScope(_metrics);

        try
        {
            return await pipeline.ExecuteAsync(async ct =>
            {
                using var callCts = CancellationTokenSource.CreateLinkedTokenSource(ct, cancellationToken);
                var headers = BuildHeaders(fault);
                var options = new CallOptions(headers: headers, deadline: DateTime.UtcNow.Add(_deadline), cancellationToken: callCts.Token);
                return await _client.ListProductsAsync(new ListProductsRequest(), options)
                    .ResponseAsync
                    .ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (BrokenCircuitException)
        {
            _metrics.RecordCircuitRejected();
            _metrics.RecordFailure();
            throw;
        }
        catch (Exception)
        {
            _metrics.RecordFailure();
            throw;
        }
    }

    public async Task<ReserveStockResponse> ReserveStockAsync(
        string productId,
        int quantity,
        string requestId,
        FaultHeaders? fault,
        CancellationToken cancellationToken)
    {
        var pipeline = _pipelines.GetPipeline(GrpcPipelineNames.Mutate);
        using var scope = new TimedScope(_metrics);

        try
        {
            return await pipeline.ExecuteAsync(async ct =>
            {
                using var callCts = CancellationTokenSource.CreateLinkedTokenSource(ct, cancellationToken);
                var headers = BuildHeaders(fault, requestId);
                var options = new CallOptions(headers: headers, deadline: DateTime.UtcNow.Add(_deadline), cancellationToken: callCts.Token);
                return await _client.ReserveStockAsync(
                        new ReserveStockRequest
                        {
                            ProductId = productId,
                            Quantity = quantity,
                            RequestId = requestId
                        },
                        options)
                    .ResponseAsync
                    .ConfigureAwait(false);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (BrokenCircuitException)
        {
            _metrics.RecordCircuitRejected();
            _metrics.RecordFailure();
            throw;
        }
        catch (Exception)
        {
            _metrics.RecordFailure();
            throw;
        }
    }

    private static Metadata BuildHeaders(FaultHeaders? fault, string? requestId = null)
    {
        var headers = new Metadata();
        var correlationId = fault?.CorrelationId ?? Guid.NewGuid().ToString("N");
        headers.Add(MetadataKeys.CorrelationId, correlationId);

        if (!string.IsNullOrWhiteSpace(requestId))
            headers.Add(MetadataKeys.RequestId, requestId);
        else if (!string.IsNullOrWhiteSpace(fault?.RequestId))
            headers.Add(MetadataKeys.RequestId, fault!.RequestId!);

        if (!string.IsNullOrWhiteSpace(fault?.FaultMode))
            headers.Add(MetadataKeys.FaultMode, fault!.FaultMode!);
        if (fault?.FaultDelayMs is int delay)
            headers.Add(MetadataKeys.FaultDelayMs, delay.ToString());
        if (fault?.FaultFailCount is int failCount)
            headers.Add(MetadataKeys.FaultFailCount, failCount.ToString());

        return headers;
    }
}

public sealed record FaultHeaders(
    string? RequestId,
    string? CorrelationId,
    string? FaultMode,
    int? FaultDelayMs,
    int? FaultFailCount);
