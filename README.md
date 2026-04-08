# 🧾 NGO Donation System

.NET 10 EF Core 9 PostgreSQL Razor Pages Cookie Auth 

STK'lar için bağış ve yardım dağıtım süreçlerini yöneten **.NET 10** tabanlı web uygulaması.

## 🚀 Özellikler

* ✅ Bağış ekleme, listeleme ve raporlama (Excel / PDF)
* 📦 Yardım dağıtımı – onay akışı ve ihtiyaç sahibi ilişkilendirme
* 🔐 Cookie tabanlı kimlik doğrulama (`Admin` / `User` rolleri)
* 📝 Denetim günlüğü (Audit Log) – JSON formatında işlem kaydı
* 📊 Raporlama – EPPlus (Excel) ve iText7 (PDF)
* 🛡️ Rol tabanlı sayfa yetkilendirmesi

## 🧱 Teknoloji Stack’i

| Katman          | Teknoloji                | Versiyon |
| --------------- | ------------------------ | -------- |
| Framework       | .NET                     | 10.0     |
| Web             | ASP.NET Core Razor Pages | \-       |
| ORM             | Entity Framework Core    | 9.0.0    |
| Veritabanı      | PostgreSQL               | 12+      |
| Authentication  | Cookie Authentication    | Built-in |
| Excel Raporlama | EPPlus                   | 8.5.0    |
| PDF Raporlama   | iText7                   | 9.5.0    |

## 📁 Proje Mimarisi


NgoDonationSystem/

├── NgoDonation.Web/          # Razor Pages (Frontend)

├── NgoDonation.Core/         # Entity'ler ve Interface'ler

├── NgoDonation.Data/         # EF Core, DbContext, Repository

├── NgoDonation.Services/     # İş mantığı (Service Layer)

└── NgoDonation.Tests/        # Unit testler
    
**Katmanlı mimari akışı:**  
 Razor Pages (UI) → Service Layer (Business Logic) → Repository Layer (Data Access) → DbContext → PostgreSQL

## ⚙️ Kurulum Adımları

### Gereksinimler

* .NET 10 SDK
* PostgreSQL 12+ (veya Docker)
* Visual Studio 2022 / VS Code / Rider

### 1\. Depoyu klonlayın

```
git clone https://github.com/your-org/ngo-donation-system.git
cd ngo-donation-system
```

### 2\. Veritabanını oluşturun (PostgreSQL)

```
CREATE DATABASE ngodonation;
```

### 3\. Bağlantı dizesini yapılandırın

`NgoDonation.Web/appsettings.json` içinde:

```
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=ngodonation;Username=postgres;Password=yourpassword"
  }
}
```

### 4\. Migration’ları uygulayın

```
cd NgoDonation.Web
dotnet ef database update --startup-project . --project ../NgoDonation.Data
```

### 5\. Uygulamayı çalıştırın

```
dotnet run --project NgoDonation.Web
```

👉 Varsayılan adres: `https://localhost:5001`

## 🗄️ Veritabanı Şeması (Özet)

* **Users** – UserId, Email, PasswordHash, Role
* **Beneficiaries** – BeneficiaryId, Name, Address, Phone
* **Donations** – DonationId, Amount, Description, UserId
* **AidDistributions** – AidId, AidType, Quantity, IsApproved, BeneficiaryId, UserId
* **AuditLogs** – LogId, Action, TableName, OldValues (JSON), NewValues (JSON), IpAddress, UserId

Tüm foreign key'ler ve indeksler migration ile otomatik oluşturulur.

## 🔐 Kimlik Doğrulama Akışı

1. Kullanıcı giriş yapar (`/Auth/Login`)
2. `AuthService` şifre hash'ini doğrular
3. Cookie oluşturulur
4. `[Authorize]` attribute'u sayfaları korur
5. Rollere göre (`Admin` / `User`) yetkilendirme yapılır

## 📄 Raporlama

* **Excel** – `DonationService.ExportToExcel()` (EPPlus)
* **PDF** – `AidDistributionService.GeneratePdfReport()` (iText7)

## 🧪 Test

```
dotnet test NgoDonation.Tests
```

## 🤝 Katkıda Bulunma

1. Fork edin
2. Özellik dalı oluşturun (`git checkout -b feature/amazing-feature`)
3. Commit edin (`git commit -m 'feat: add amazing feature'`)
4. Push yapın (`git push origin feature/amazing-feature`)
5. Pull Request açın

## 📝 Lisans

MIT Lisansı – detaylar için `LICENSE` dosyasına bakın.

---
