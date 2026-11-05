using System.Collections.Concurrent;
using GrpcPollyResilience.Contracts;

namespace GrpcPollyResilience.Catalog.Store;

public sealed class ProductRecord
{
    public required string ProductId { get; init; }
    public required string Name { get; init; }
    public int Stock { get; set; }
    public double UnitPrice { get; init; }
}

public sealed class ReservationRecord
{
    public required string ReservationId { get; init; }
    public required string ProductId { get; init; }
    public required int Quantity { get; init; }
    public required string RequestId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// In-memory ürün ve rezervasyon deposu (lab; DB yok).
/// </summary>
public sealed class ProductStore
{
    private readonly ConcurrentDictionary<string, ProductRecord> _products = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ReservationRecord> _reservationsByRequestId = new(StringComparer.Ordinal);

    public ProductStore()
    {
        Seed();
    }

    private void Seed()
    {
        Upsert(new ProductRecord { ProductId = "p-100", Name = "Kablosuz Mouse", Stock = 50, UnitPrice = 349.90 });
        Upsert(new ProductRecord { ProductId = "p-200", Name = "Mekanik Klavye", Stock = 30, UnitPrice = 1899.00 });
        Upsert(new ProductRecord { ProductId = "p-300", Name = "USB-C Hub", Stock = 80, UnitPrice = 599.50 });
        Upsert(new ProductRecord { ProductId = "p-400", Name = "Laptop Standı", Stock = 20, UnitPrice = 449.00 });
    }

    public void Upsert(ProductRecord product) => _products[product.ProductId] = product;

    public ProductRecord? Get(string productId) =>
        _products.TryGetValue(productId, out var p) ? p : null;

    public IReadOnlyList<ProductRecord> List() =>
        _products.Values.OrderBy(p => p.ProductId, StringComparer.OrdinalIgnoreCase).ToList();

    public bool TryGetReservation(string requestId, out ReservationRecord? reservation) =>
        _reservationsByRequestId.TryGetValue(requestId, out reservation);

    public ReservationRecord Reserve(string requestId, string productId, int quantity)
    {
        if (string.IsNullOrWhiteSpace(requestId))
            throw new ArgumentException("requestId zorunludur.", nameof(requestId));

        if (_reservationsByRequestId.TryGetValue(requestId, out var existing))
            return existing;

        var product = Get(productId)
            ?? throw new KeyNotFoundException($"Ürün bulunamadı: {productId}");

        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Miktar pozitif olmalıdır.");

        lock (product)
        {
            // Çift kontrol (idempotency): kilit altında tekrar bak.
            if (_reservationsByRequestId.TryGetValue(requestId, out existing))
                return existing;

            if (product.Stock < quantity)
                throw new InvalidOperationException($"Yetersiz stok. Mevcut: {product.Stock}, istenen: {quantity}");

            product.Stock -= quantity;
            var record = new ReservationRecord
            {
                ReservationId = Guid.NewGuid().ToString("N"),
                ProductId = productId,
                Quantity = quantity,
                RequestId = requestId,
                CreatedAt = DateTimeOffset.UtcNow
            };

            if (!_reservationsByRequestId.TryAdd(requestId, record))
            {
                // Başka thread kazandıysa stoku geri al ve mevcut kaydı döndür.
                product.Stock += quantity;
                return _reservationsByRequestId[requestId];
            }

            return record;
        }
    }

    public Product ToProto(ProductRecord record) => new()
    {
        ProductId = record.ProductId,
        Name = record.Name,
        Stock = record.Stock,
        UnitPrice = record.UnitPrice
    };
}
