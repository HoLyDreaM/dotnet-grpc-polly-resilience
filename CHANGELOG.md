# Değişiklik Günlüğü

## 0.1.2 — 2026-12-26

### Düzeltildi

- İlgili makale bağlantıları blogdaki güncel adreslerle değiştirildi

## 0.1.1 — 2026-11-05

### Güvenlik / lab sınırları

- Fault `DelayMs` ve `x-fault-delay-ms` değeri `Math.Clamp(..., 0, 5000)` ile sınırlandı (negatif metadata güvenli)
- README ve üretim dokümanlarında AuthN/AuthZ yokluğu, `/admin/faults` / `x-fault-*` lab-only ve `0.0.0.0` LAN uyarısı netleştirildi
- `IsRetryable(DeadlineExceeded) == false` theory satırı eklendi

## 0.1.0 — 2026-11-05

### Eklendi

- `GrpcPollyResilience.Contracts` — `catalog.proto` (GetProduct, ListProducts, ReserveStock) ve metadata anahtarları
- `GrpcPollyResilience.Catalog` — gRPC sunucu (`http://0.0.0.0:5101`), in-memory stok, fault interceptor, `/admin/faults`, idempotent `ReserveStock`
- `GrpcPollyResilience.OrdersApi` — Minimal API (`http://0.0.0.0:5102`), gRPC istemci, Polly v8 `grpc-read` / `grpc-mutate` pipeline, metrik uçları
- Birim testleri: happy path, transient retry, circuit fast-fail, mutate kör retry yok, idempotent replay, iptalde retry yok
- Türkçe dokümantasyon: README, MIMARI, PROTO-SOZLESME, TEST-PLANI, URETIM-KONTROL
