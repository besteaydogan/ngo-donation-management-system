# Mimari

Ngo Donation System, sorumlulukları birbirinden ayıran dört uygulama katmanından oluşur.

```text
Web (MVC + REST API)
        |
Services (iş kuralları)
        |
Data (EF Core + repository)
        |
Core (entity ve arayüzler)
        |
PostgreSQL
```

## Katmanlar

- **NgoDonation.Core:** Veritabanı entity'lerini ve katmanlar arası ortak arayüzleri içerir.
- **NgoDonation.Data:** `AppDbContext`, entity ilişkileri, repository ve audit log üretiminden sorumludur.
- **NgoDonation.Services:** Kimlik doğrulama, bağış, yardım dağıtımı, bildirim ve arka plan görevlerini içerir.
- **NgoDonation.Web:** MVC controller/view yapısını, REST API controller'larını ve dependency injection yapılandırmasını barındırır.
- **NgoDonation.Tests:** İş kurallarını EF Core InMemory ve xUnit ile doğrular.

## Temel Akışlar

Bağış kaydı oluşturulduğunda nakit stoğu güncellenir ve değişiklik audit log'a eklenir. Yardım talebi, türüne ve miktarına göre doğrudan onaylanır veya bekleyen onay listesine alınır. Onaylanan yardım ilgili stoktan düşülür.

Kimlik doğrulama cookie tabanlıdır. Controller erişimleri `SystemAdmin`, `Volunteer` ve `Auditor` rolleriyle sınırlandırılır.

## Teknik Notlar

- Veritabanı PostgreSQL üzerinde EF Core ile yönetilir.
- API keşfi geliştirme sırasında Swagger üzerinden yapılabilir.
- E-posta ve SMS servisleri şu anda mock implementasyon kullanır.
- Veritabanı şeması mevcut uygulamada başlangıç sırasında oluşturulur; EF Core migrations yapısına geçiş planlanmaktadır.
