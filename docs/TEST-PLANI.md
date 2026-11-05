# Test Planı

## Kapsam

Broker ve veritabanı yoktur. Testler Polly pipeline, ProductStore ve Catalog gRPC servis mantığına odaklanır.

## Senaryolar

| # | Senaryo | Beklenen |
|---|---------|----------|
| 1 | Happy path read | Tek deneme, başarı |
| 2 | Transient UNAVAILABLE | 3 deneme (2 retry), sonra başarı |
| 3 | NOT_FOUND | Retry yok |
| 4 | Circuit open | 5 mutate hatası sonrası `BrokenCircuitException`, callback çalışmaz |
| 5 | Mutate UNAVAILABLE | Tek deneme (kör retry yok) |
| 6 | Idempotent reserve | Aynı request-id → aynı reservation, `replayed=true` |
| 7 | Cancellation | Retry yok |
| 8 | IsRetryable matrisi | Sözleşme kodları |

## Çalıştırma

```text
cd d:\SoftWare\dotnet-grpc-polly-resilience
dotnet test
```

## Manuel lab (isteğe bağlı)

1. Catalog ve OrdersApi’yi başlatın.
2. `x-fault-mode=fail_then_succeed&x-fault-fail-count=2` ile GET product.
3. `/metrics/resilience` üzerinde retry sayısını doğrulayın.
4. Aynı `x-request-id` ile iki kez POST `/reserve` — ikinci yanıt `replayed: true`.
