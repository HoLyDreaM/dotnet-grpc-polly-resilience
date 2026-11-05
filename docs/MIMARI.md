# Mimari

**Proje kökü:** `dotnet-grpc-polly-resilience/` (`d:\SoftWare\dotnet-grpc-polly-resilience`)

## Bileşenler

```text
[HTTP istemci]
      │
      ▼
OrdersApi (:5102)  ──Polly──►  Catalog gRPC (:5101)
  Minimal API                    In-memory ProductStore
  CatalogClientService           FaultInterceptor
  grpc-read / grpc-mutate        Idempotent ReserveStock
```

## Katman sorumlulukları

| Proje | Sorumluluk |
|-------|------------|
| Contracts | `catalog.proto`, paylaşılan metadata anahtarları, codegen |
| Catalog | Ürün/stok, fault lab, rezervasyon idempotency |
| OrdersApi | HTTP yüzeyi, gRPC istemci, Polly pipeline, basit metrik |
| Tests | Politika ve depo davranış doğrulaması (broker/DB yok) |

## Dayanıklılık kararları

1. **Sınıflandırma:** Salt okuma (`GetProduct`, `ListProducts`) ile mutate (`ReserveStock`) ayrılır.
2. **Zaman bütçesi:** Toplam 5 sn, deneme 1 sn, gRPC deadline ~4 sn.
3. **Retry:** Yalnız geçici kodlar; iptal ve iş kuralı hataları yeniden denenmez.
4. **Circuit breaker:** 30 sn pencerede en az 5 hata ve %100 başarısızlık oranı → 15 sn açık.
5. **Idempotency:** `x-request-id` ile sunucu tarafı rezervasyon anahtarı.

## Veri

In-memory `ConcurrentDictionary`. Kalıcılık, dağıtık kilit veya dış kuyruk yoktur; örnek eğitim amaçlıdır.
