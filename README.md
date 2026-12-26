# NGO Donation System

STK'ların bağış, yardım dağıtımı ve stok süreçlerini tek panelden yönetebilmesi için geliştirilmiş ASP.NET Core MVC uygulaması.

![.NET](https://img.shields.io/badge/.NET-9.0-512BD4)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-12%2B-4169E1)
![License](https://img.shields.io/badge/license-MIT-green)

## Özellikler

- Bağışçı ve bağış kayıtlarının yönetimi
- Excel formatında bağış raporu
- İhtiyaç sahibi ve yardım dağıtım takibi
- Limit bazlı yardım onay akışı
- Stok ve kritik seviye bildirimleri
- `SystemAdmin`, `Volunteer` ve `Auditor` rolleri
- Cookie tabanlı kimlik doğrulama ve denetim günlüğü
- REST API ve Swagger arayüzü

## Teknolojiler

| Alan | Teknoloji |
| --- | --- |
| Uygulama | .NET 9, ASP.NET Core MVC |
| Veri erişimi | Entity Framework Core 9 |
| Veritabanı | PostgreSQL 12+ |
| Arayüz | Razor Views, Bootstrap, jQuery |
| Raporlama | EPPlus |
| Test | xUnit, Moq, EF Core InMemory |

## Proje Yapısı

```text
NgoDonation.Core/      Entity ve ortak arayüzler
NgoDonation.Data/      DbContext ve repository katmanı
NgoDonation.Services/  İş kuralları ve servisler
NgoDonation.Web/       MVC arayüzü ve REST API
NgoDonation.Tests/     Birim testleri
```

Katmanların sorumlulukları için [mimari dokümanına](docs/architecture.md) bakabilirsiniz.

## Hızlı Başlangıç

Gereksinimler:

- .NET 9 SDK
- PostgreSQL 12 veya üzeri

```powershell
git clone https://github.com/besteaydogan/NgoDonationSystem.git
cd NgoDonationSystem
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Database=ngodonation;Username=postgres;Password=yourpassword"
dotnet run --project NgoDonation.Web
```

Uygulama ilk çalıştırmada veritabanı şemasını ve geliştirme amaçlı örnek verileri oluşturur. Yerel adresler terminal çıktısında veya `NgoDonation.Web/Properties/launchSettings.json` dosyasında gösterilir.

> [!WARNING]
> Mevcut başlangıç kullanıcısı yalnızca yerel geliştirme içindir. Uygulamayı internete açık veya üretim ortamında çalıştırmadan önce [yapılandırma](docs/configuration.md) ve [güvenlik](SECURITY.md) notlarını inceleyin.

## Roller

| Rol | Temel erişim |
| --- | --- |
| `SystemAdmin` | Sistem yönetimi ve tüm operasyonlar |
| `Volunteer` | Bağış, yardım ve stok operasyonları |
| `Auditor` | Kayıt ve raporları görüntüleme |

## Testler

```powershell
dotnet test NgoDonationSystem.sln
```

Mevcut test paketi kimlik doğrulama ve yardım dağıtımı iş kurallarını kapsar.

Web ekranı ve REST API aynı yardım onay işlemini kullanır. Yalnızca bekleyen talebi onaylayan işlem stoğu düşürür. Nakit gideri ve denetim kayıtları aynı veritabanı işleminde kaydedilir. Yardım denetim kaydında talep kimliği ve onayı veren kullanıcı bulunur.

Eşzamanlı onay testini çalıştırmak için `NGO_APPROVAL_TEST_POSTGRES` ortam değişkenine test PostgreSQL sunucusunun bağlantı dizesini verin ve `dotnet test NgoDonationSystem.sln --filter AidApprovalPostgresTests` komutunu çalıştırın. Test, bağlantıdaki rol ile benzersiz adlı geçici bir veritabanı oluşturup bitince kaldırır.

## API

Uygulama çalışırken Swagger arayüzüne `/swagger` yolundan erişilebilir. API uçları bağış, yardım, stok, yönetim ve dashboard işlemlerini kapsar.

## Dokümantasyon

- [Mimari](docs/architecture.md)
- [Yapılandırma](docs/configuration.md)
- [Güvenlik politikası](SECURITY.md)

## Lisans

Bu proje [MIT Lisansı](LICENSE) ile lisanslanmıştır.
