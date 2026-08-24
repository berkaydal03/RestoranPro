# Sürüm Geçmişi

Müşteriye giden her sürüm buraya yazılır. Bir sorun bildirildiğinde, o
kurulumdaki sürümün neleri içerdiği buradan görülür.

Çalışan sürüm, uygulama açılışında kayda geçer:

```bash
docker compose logs uygulama | grep sürüm
```

---

## 1.0.0

İlk ürünleştirilmiş sürüm. Bu sürümden önce sistem yalnızca geliştirme
makinesinde çalışıyordu; müşteriye kurulabilir değildi.

### Kurulum ve dağıtım

- Şema kurulumu otomatikleşti. Açılışta eksik göçler uygulanır, uygulanmışlar
  atlanır. Elle SQL çalıştırma dönemi bitti.
- Docker ile tek komutluk kurulum (`docker compose up -d`).
- Veritabanı bağlantısı koddan çıkarıldı, ortam değişkeninden geliyor.
- Yeni kurulumda ilk yönetici hesabı otomatik oluşuyor. Önceden yeni bir
  kuruluma hiç giriş yapılamıyordu.
- Oturumlar ve şifreleme anahtarları veritabanına taşındı; güncellemede
  kullanıcılar sistemden düşmüyor.

### Güvenlik

- Şifreler PBKDF2 ile saklanıyor (önceden tuzsuz SHA-256). Mevcut kullanıcılar
  ilk girişlerinde sessizce yeni yönteme taşınıyor, şifre sıfırlama gerekmiyor.
- XSS açığı kapatıldı. Kullanıcının girdiği metinler artık kaçışlanıyor;
  önceden bir kasiyer, rezervasyon adına gömdüğü kodu yöneticinin oturumunda
  çalıştırabiliyordu.
- CSRF koruması (SameSite çerez + doğrulama jetonu).
- Giriş ucunda hız sınırı: 5 dakikada 10 deneme.
- Swagger üretimde kapalı.

### İşletme

- HTTPS: ters vekil ile şifreli bağlantı. Gerçek alan adında sertifika
  otomatik alınıp yenileniyor; yerel kurulumda kendi sertifikası üretiliyor.
  HTTP istekleri HTTPS'e yönlendiriliyor. Uygulama artık dışarıya doğrudan
  açık değil, yalnızca vekil üzerinden erişiliyor.

- `/saglik` ucu: uygulamanın veritabanına gerçekten erişip erişemediğini sınar.
- Kayıtlar dosyaya yazılıyor, 30 gün saklanıyor, konteyner silinse de kalıyor.
- Her gece 04:00'te otomatik yedek; alınan yedeğin okunabilirliği doğrulanıyor.
- Yedekler makine dışına da kopyalanıyor (`YEDEK_HEDEF`).
- Geri yükleme betiği; makine tamamen kaybolduğunda dış kopyadan dönülebiliyor.
- `ISLETME.md`: kurulum sonrası işletme kılavuzu.

### Geliştirme

- 41 otomatik test. Para yolları (adisyon toplamı, ödeme, stok düşümü) gerçek
  veritabanına karşı test ediliyor.
- Her gönderimde otomatik derleme, test ve imaj doğrulaması.

### Bilinen sınırlar

- Uzaktan izleme yok; komutlar sistemin kurulu olduğu makinede çalışır.
- Otomatik uyarı yok; sistem çökerse kimse haber vermiyor.
- Alan adı olmayan kurulumlarda tarayıcı sertifika uyarısı verir; kök
  sertifikanın cihazlara kurulması gerekir (bkz. ISLETME.md 4b).
- ÖKC (yazarkasa) entegrasyonu ve KVKK süreçleri tamamlanmadı.
