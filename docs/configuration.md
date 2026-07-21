# Yapılandırma

Uygulama ASP.NET Core'un standart configuration sırasını kullanır. Parola veya erişim anahtarı gibi değerleri repoya eklemek yerine environment variable ile tanımlayın.

## Veritabanı

PowerShell oturumunda bağlantı dizesini tanımlamak için:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Database=ngodonation;Username=postgres;Password=yourpassword"
dotnet run --project NgoDonation.Web
```

Bash veya benzeri bir kabukta:

```bash
export ConnectionStrings__DefaultConnection="Host=localhost;Database=ngodonation;Username=postgres;Password=yourpassword"
dotnet run --project NgoDonation.Web
```

## Ortamlar

- `Development`: Yerel geliştirme için kullanılır.
- `Production`: HSTS ve genel hata sayfasını etkinleştirir.

`ASPNETCORE_ENVIRONMENT` değeriyle ortam seçilebilir.

Swagger arayüzü mevcut yapılandırmada tüm ortamlarda açıktır. Üretime çıkmadan önce yalnızca geliştirme ortamında etkinleştirilmelidir.

## Geliştirme Verileri

Uygulama ilk çalıştırmada roller, sistem ayarları, nakit stok kalemi ve yerel geliştirme için bir yönetici hesabı oluşturur. Bu davranış mevcut haliyle üretim kullanımı için uygun değildir; üretime çıkmadan önce seed hesabı ortam değişkenleriyle yönetilmeli veya devre dışı bırakılmalıdır.

## Harici Servisler

E-posta ve SMS bildirimleri mock servisler üzerinden çalışır. Gerçek sağlayıcı kullanılırken kimlik bilgileri environment variable veya ayrı bir secret store üzerinden verilmelidir.
