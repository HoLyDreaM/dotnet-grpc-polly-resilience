using Grpc.Core;
using GrpcPollyResilience.Catalog.Services;
using GrpcPollyResilience.Catalog.Store;
using GrpcPollyResilience.Contracts;
using Microsoft.Extensions.Logging.Abstractions;

namespace GrpcPollyResilience.Tests;

public sealed class CatalogServiceIdempotencyTests
{
    [Fact]
    public async Task ReserveStock_Replay_ReturnsReplayedTrue()
    {
        var store = new ProductStore();
        var svc = new CatalogGrpcService(store, NullLogger<CatalogGrpcService>.Instance);
        var requestId = "http-replay-1";
        var headers = new Metadata { { MetadataKeys.RequestId, requestId } };
        var context = new TestServerCallContext(headers);

        var first = await svc.ReserveStock(new ReserveStockRequest
        {
            ProductId = "p-100",
            Quantity = 1,
            RequestId = requestId
        }, context);

        var second = await svc.ReserveStock(new ReserveStockRequest
        {
            ProductId = "p-100",
            Quantity = 1,
            RequestId = requestId
        }, context);

        Assert.True(first.Success);
        Assert.False(first.Replayed);
        Assert.True(second.Success);
        Assert.True(second.Replayed);
        Assert.Equal(first.ReservationId, second.ReservationId);
    }

    [Fact]
    public async Task GetProduct_HappyPath()
    {
        var store = new ProductStore();
        var svc = new CatalogGrpcService(store, NullLogger<CatalogGrpcService>.Instance);
        var context = new TestServerCallContext(new Metadata());

        var product = await svc.GetProduct(new GetProductRequest { ProductId = "p-100" }, context);

        Assert.Equal("p-100", product.ProductId);
        Assert.False(string.IsNullOrWhiteSpace(product.Name));
    }

    private sealed class TestServerCallContext : ServerCallContext
    {
        private readonly Metadata _requestHeaders;

        public TestServerCallContext(Metadata requestHeaders)
        {
            _requestHeaders = requestHeaders;
        }

        protected override string MethodCore => "/catalog.CatalogService/ReserveStock";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1:1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(1);
        protected override Metadata RequestHeadersCore => _requestHeaders;
        protected override CancellationToken CancellationTokenCore => CancellationToken.None;
        protected override Metadata ResponseTrailersCore { get; } = new();
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new AuthContext(null, new Dictionary<string, List<AuthProperty>>());

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
