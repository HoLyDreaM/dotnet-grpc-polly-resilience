İlgili makale: [gRPC Polly Dayanıklılık Mimarisi: .NET 8 ile 6 Kritik Adım](https://www.mehmet-ozdemir.com.tr/net-8-ile-dayanikli-mikroservis-iletisimi-grpc-resiliencepolly-uygulamasi/)

# gRPC Polly Dayanıklılık Mimarisi (.NET 8)

**Proje kökü:** `dotnet-grpc-polly-resilience/` (`d:\SoftWare\dotnet-grpc-polly-resilience`)

.NET 8 eğitim örneği. Catalog gRPC sunucusu ile Orders Minimal API istemcisi arasında Polly v8 timeout, retry ve circuit breaker politikalarını gösterir. Gerçek veritabanı, message broker veya secret yoktur.

## Bu Proje Neyi Gösteriyor?

| Katman | Port | Rol |
|--------|------|-----|
| Catalog | `5101` | gRPC sunucu, in-memory ürün/stok, fault enjeksiyonu, idempotent rezervasyon |
| OrdersApi | `5102` | HTTP → gRPC istemci, `grpc-read` / `grpc-mutate` Polly pipeline |
| Tests | — | Retry, circuit, mutate güvenlik, iptal, idempotency |

### Polly sırası (dış → iç)

```text
Total Timeout (5s)
  → Retry (yalnız grpc-read: max 2 retry / 3 deneme, 200ms üstel + jitter)
    → Circuit Breaker (5 hata / 30s örnekleme → 15s açık)
      → Attempt Timeout (1s)
        → gRPC çağrısı (deadline + CancellationToken)
```

### Read vs Mutate

| Pipeline | Retry | Kullanım |
|----------|-------|----------|
| `grpc-read` | Evet (UNAVAILABLE, RESOURCE_EXHAUSTED) | GetProduct, ListProducts |
| `grpc-mutate` | **Yok** | ReserveStock (`x-request-id` idempotency) |

Yeniden denenmeyen kodlar: `NOT_FOUND`, `INVALID_ARGUMENT`, `ALREADY_EXISTS`, `FAILED_PRECONDITION`, `CANCELLED`. İptal edilen çağrıda retry yapılmaz.

## Çalıştırma

Gereksinim: .NET SDK 8 (`net8.0`).

```text
cd d:\SoftWare\dotnet-grpc-polly-resilience
dotnet run --project src/GrpcPollyResilience.Catalog
dotnet run --project src/GrpcPollyResilience.OrdersApi
```

| Ortam | Catalog | OrdersApi |
|-------|---------|-----------|
| Windows | `http://localhost:5101` | `http://localhost:5102` |
| Debian / Playwright | `http://192.168.1.49:5101` | `http://192.168.1.49:5102` |

Her iki uygulama `http://0.0.0.0:<port>` üzerinden dinler.

### Örnek istekler

```text
curl.exe http://localhost:5102/products
curl.exe http://localhost:5102/products/p-100
curl.exe -X POST http://localhost:5102/reserve -H "Content-Type: application/json" -H "x-request-id: demo-1" -d "{\"productId\":\"p-100\",\"quantity\":1}"
curl.exe "http://localhost:5102/products/p-100?x-fault-mode=fail_then_succeed&x-fault-fail-count=2"
curl.exe http://localhost:5102/metrics/resilience
curl.exe http://localhost:5101/admin/faults
```

Catalog adresi: `Catalog:Address` (`appsettings.json` / `appsettings.Example.json`). Secret commit edilmez; `.env` yok sayılır.

## Test

```text
cd d:\SoftWare\dotnet-grpc-polly-resilience
dotnet build
dotnet test
```

## Dosyalar

```text
src/GrpcPollyResilience.Contracts/   # catalog.proto + codegen
src/GrpcPollyResilience.Catalog/     # gRPC :5101
src/GrpcPollyResilience.OrdersApi/   # Minimal API :5102
tests/GrpcPollyResilience.Tests/
docs/MIMARI.md
docs/PROTO-SOZLESME.md
docs/TEST-PLANI.md
docs/URETIM-KONTROL.md
```

## Üretim kontrol notları

- AuthN/AuthZ bu laboratuvarda **kasıtlı olarak yoktur**; üretimde zorunludur.
- `/admin/faults` ve `x-fault-*` metadata kimlik koruması olmadan açıktır; yalnızca lab içindir — üretimde kapatın veya sıkı yetkilendirin.
- `http://0.0.0.0` LAN dinleme geliştirme içindir; üretimde TLS / mTLS ve ağ sınırı olmadan dışarı açmayın.
- Her bağımlılık için ayrı Polly profili kullanın; tek global politika tüm servislere uygulanmasın.
- Durum değiştiren RPC’lerde kör retry yok; idempotency anahtarı zorunlu.
- Retry, timeout ve circuit metriklerini birlikte izleyin (p50/p95/p99, retry sayısı, circuit açık süresi).
- Ayrıntı: `docs/URETIM-KONTROL.md`

## Yazar

**Mehmet Özdemir**

Web Sitesi: [https://www.mehmet-ozdemir.com.tr/](https://www.mehmet-ozdemir.com.tr/)

GitHub: [https://github.com/HoLyDreaM/dotnet-grpc-polly-resilience](https://github.com/HoLyDreaM/dotnet-grpc-polly-resilience)

Lisans: MIT (bkz. `LICENSE`)
