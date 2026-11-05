using Grpc.Core;
using GrpcPollyResilience.Catalog.Store;
using GrpcPollyResilience.Contracts;

namespace GrpcPollyResilience.Catalog.Services;

public sealed class CatalogGrpcService : CatalogService.CatalogServiceBase
{
    private readonly ProductStore _store;
    private readonly ILogger<CatalogGrpcService> _logger;

    public CatalogGrpcService(ProductStore store, ILogger<CatalogGrpcService> logger)
    {
        _store = store;
        _logger = logger;
    }

    public override Task<Product> GetProduct(GetProductRequest request, ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "product_id zorunludur."));

        var product = _store.Get(request.ProductId);
        if (product is null)
            throw new RpcException(new Status(StatusCode.NotFound, $"Ürün bulunamadı: {request.ProductId}"));

        return Task.FromResult(_store.ToProto(product));
    }

    public override Task<ListProductsResponse> ListProducts(ListProductsRequest request, ServerCallContext context)
    {
        var response = new ListProductsResponse();
        response.Products.AddRange(_store.List().Select(_store.ToProto));
        return Task.FromResult(response);
    }

    public override Task<ReserveStockResponse> ReserveStock(ReserveStockRequest request, ServerCallContext context)
    {
        var requestId = First(context.RequestHeaders, MetadataKeys.RequestId)
            ?? request.RequestId;

        if (string.IsNullOrWhiteSpace(requestId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "x-request-id (veya request_id) zorunludur."));

        if (string.IsNullOrWhiteSpace(request.ProductId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "product_id zorunludur."));

        if (request.Quantity <= 0)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "quantity pozitif olmalıdır."));

        if (_store.TryGetReservation(requestId, out var existing) && existing is not null)
        {
            _logger.LogInformation(
                "Idempotent replay: requestId={RequestId} reservationId={ReservationId}",
                requestId, existing.ReservationId);

            return Task.FromResult(new ReserveStockResponse
            {
                Success = true,
                ReservationId = existing.ReservationId,
                Message = "Önceki rezervasyon yeniden oynatıldı.",
                Replayed = true
            });
        }

        try
        {
            var record = _store.Reserve(requestId, request.ProductId, request.Quantity);

            // Reserve içinde başka thread aynı requestId ile kazandıysa aynı reservation döner;
            // stok yalnızca bir kez düşer. Early-return dışındaki çağrıda replayed=false.
            _logger.LogInformation(
                "Stok rezerve edildi: requestId={RequestId} productId={ProductId} qty={Qty} reservationId={ReservationId}",
                requestId, request.ProductId, request.Quantity, record.ReservationId);

            return Task.FromResult(new ReserveStockResponse
            {
                Success = true,
                ReservationId = record.ReservationId,
                Message = "Rezervasyon oluşturuldu.",
                Replayed = false
            });
        }
        catch (KeyNotFoundException ex)
        {
            throw new RpcException(new Status(StatusCode.NotFound, ex.Message));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            throw new RpcException(new Status(StatusCode.FailedPrecondition, ex.Message));
        }
    }

    private static string? First(Metadata metadata, string key)
    {
        var entry = metadata.FirstOrDefault(e =>
            string.Equals(e.Key, key, StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(entry?.Value) ? null : entry!.Value;
    }
}
