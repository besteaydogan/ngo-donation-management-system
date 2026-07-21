# Güvenlik Politikası

## Güvenlik Bildirimi

Bir güvenlik açığı tespit ederseniz herkese açık issue oluşturmadan önce repository sahibiyle GitHub üzerinden özel iletişim kurun. Bildirimde etkilenen bileşeni, yeniden üretme adımlarını ve olası etkisini paylaşın.

## Üretim Kullanımı

Bu proje mevcut haliyle geliştirme ve değerlendirme amaçlıdır. Üretime alınmadan önce en az aşağıdaki kontroller tamamlanmalıdır:

- Veritabanı parolalarını ve diğer gizli değerleri kaynak koddan kaldırın.
- Varsayılan geliştirme hesabını kapatın veya parolasını güvenli yapılandırmadan sağlayın.
- Parola saklama mekanizmasını uyarlanabilir ve salt kullanan bir algoritmayla değiştirin.
- HTTPS, cookie ve reverse proxy ayarlarını dağıtım ortamına göre doğrulayın.
- Swagger arayüzünü yalnızca gerekli ortamlarda açın.
- Gerçek e-posta ve SMS sağlayıcılarının erişim anahtarlarını secret store içinde tutun.

## Desteklenen Sürümler

Proje aktif geliştirme aşamasındadır; yalnızca varsayılan branch'in en güncel sürümü için güvenlik düzeltmesi planlanır.
