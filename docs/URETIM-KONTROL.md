# Üretim Kontrol Listesi

Bu depo laboratuvar örneğidir. Üretime taşımadan önce:

## Zorunlu kapatmalar

- [ ] `/admin/faults` HTTP uçlarını kaldırın veya sıkı yetkilendirin (lab’de AuthN/AuthZ yok)
- [ ] `x-fault-*` metadata kabulünü istemci ve sunucuda kapatın
- [ ] Lab’de `x-fault-delay-ms` / admin `DelayMs` üst sınırı **5000 ms** (`Math.Clamp`); üretimde fault yolunu tamamen kapatın
- [ ] Geliştirme `0.0.0.0` LAN binding notunu gözden geçirin; TLS / mTLS planlayın

## Politika

- [ ] Her bağımlılık için ayrı timeout / retry / circuit profili
- [ ] Mutate RPC’lerde retry kapalı; idempotency anahtarı zorunlu
- [ ] Toplam zaman bütçesi ≥ (deneme × timeout) + backoff üst sınırı kontrolü
- [ ] `CANCELLED` / istemci iptalinde retry yok

## Gözlemlenebilirlik

- [ ] Retry sayısı, circuit open süresi, p95/p99 gecikme alarmları
- [ ] Correlation id uçtan uca taşınıyor
- [ ] Hata oranına göre kademeli dağıtım / geri alma planı

## Veri

- [ ] In-memory store yerine dayanıklı depo
- [ ] Idempotency kaydı TTL / temizleme stratejisi
- [ ] Secret ve connection string yalnızca secret store / ortam değişkeni

## Güvenlik

- [ ] AuthN/AuthZ
- [ ] Rate limit / kota
- [ ] Girdi doğrulama (miktar, kimlik formatı)
