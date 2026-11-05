# Proto Sözleşmesi

**Dosya:** `src/GrpcPollyResilience.Contracts/Protos/catalog.proto`

## RPC

| RPC | Tür | Retry (istemci) | Not |
|-----|-----|-----------------|-----|
| `GetProduct` | Read | Evet (geçici) | `product_id` zorunlu |
| `ListProducts` | Read | Evet (geçici) | Seed ürün listesi |
| `ReserveStock` | Mutate | **Hayır** | `x-request-id` / `request_id` zorunlu |

## Metadata

| Anahtar | Amaç |
|---------|------|
| `x-request-id` | Idempotency (mutate) |
| `x-correlation-id` | İzleme |
| `x-fault-mode` | Lab hata enjeksiyonu |
| `x-fault-delay-ms` | Gecikme (ms); sunucu `0…5000` aralığına sıkıştırır (negatif → 0) |
| `x-fault-fail-count` | `fail_then_succeed` eşiği |

## Fault modları (lab)

`none`, `delay`, `unavailable`, `resource_exhausted`, `internal`, `not_found`, `fail_then_succeed`

## Durum kodları ve retry

| Kod | Retry? |
|-----|--------|
| `UNAVAILABLE` | Evet |
| `RESOURCE_EXHAUSTED` | Evet |
| `NOT_FOUND` | Hayır |
| `INVALID_ARGUMENT` | Hayır |
| `ALREADY_EXISTS` | Hayır |
| `FAILED_PRECONDITION` | Hayır |
| `CANCELLED` | Hayır |
| `DEADLINE_EXCEEDED` | Hayır |

## ReserveStock yanıtı

- `success`, `reservation_id`, `message`, `replayed`
- Aynı `x-request-id` ile tekrar çağrı → `replayed=true`, stok ikinci kez düşmez
