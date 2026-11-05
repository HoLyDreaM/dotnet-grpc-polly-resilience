using GrpcPollyResilience.Catalog.Store;

namespace GrpcPollyResilience.Tests;

public sealed class ProductStoreTests
{
    [Fact]
    public void Seed_ContainsProducts()
    {
        var store = new ProductStore();
        Assert.True(store.List().Count >= 4);
        Assert.NotNull(store.Get("p-100"));
    }

    [Fact]
    public void Reserve_HappyPath_DecrementsStock()
    {
        var store = new ProductStore();
        var before = store.Get("p-100")!.Stock;
        var reservation = store.Reserve("req-1", "p-100", 2);

        Assert.False(string.IsNullOrWhiteSpace(reservation.ReservationId));
        Assert.Equal(before - 2, store.Get("p-100")!.Stock);
    }

    [Fact]
    public void Reserve_IdempotentReplay_SameReservation_NoDoubleStockDrop()
    {
        var store = new ProductStore();
        var before = store.Get("p-200")!.Stock;

        var first = store.Reserve("idem-42", "p-200", 3);
        var second = store.Reserve("idem-42", "p-200", 3);

        Assert.Equal(first.ReservationId, second.ReservationId);
        Assert.Equal(before - 3, store.Get("p-200")!.Stock);
        Assert.True(store.TryGetReservation("idem-42", out var found));
        Assert.Equal(first.ReservationId, found!.ReservationId);
    }

    [Fact]
    public void Reserve_InsufficientStock_Throws()
    {
        var store = new ProductStore();
        Assert.Throws<InvalidOperationException>(() => store.Reserve("req-x", "p-400", 10_000));
    }
}
