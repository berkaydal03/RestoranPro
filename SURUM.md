# Sürüm Geçmişi

Müşteriye giden her sürüm buraya yazılır. Bir sorun bildirildiğinde, o
kurulumdaki sürümün neleri içerdiği buradan görülür.

Çalışan sürüm, uygulama açılışında kayda geçer:

```bash
docker compose logs uygulama | grep sürüm
```

---

## 1.1.0

Depo herkese açık hale getirilmeden önce yapılan güvenlik ve temizlik turu.

### Gizlilik

- Depo geçmişindeki gerçek kişisel veriler kaldırıldı. Projenin ilk
  günlerinden kalan `rezervasyonlar.json` ve `personeller.json` dosyaları
  gerçek ad soyad ve telefon numaraları taşıyordu; dosyalar silinmişti ama
  geçmişte durdukları için okunabiliyorlardı.
- Kılavuzlardaki komut örnekleri geliştirme makinesinin kullanıcı ve
  bilgisayar adını taşıyordu; genel örneklerle değiştirildi.

### Güvenlik

- **Uygulama veritabanına artık `sa` ile bağlanmıyor.** Yalnızca kendi
  veritabanının sahibi olan ayrı bir hesap kullanılıyor. Uygulamada bulunacak
  bir açık, sunucunun tamamını değil yalnızca bu veritabanını etkiliyor.
- **SSRF kapatıldı.** Menü içe aktarım uçları, istekle gelen adresi denetlemeden
  tarayıcıya veriyordu; tarayıcı sunucunun içinde çalıştığı için bu uç
  "sunucuya istediğim yere istek attırma" aracıydı. Artık yalnızca http/https
  ve yalnızca genel internet adresleri kabul ediliyor.
- **Pasife alınan kullanıcının açık oturumu anında geçersizleşiyor.** Önceden
  yetki kararı yalnızca oturumdaki role bakıyordu ve o değer girişten sonra hiç
  doğrulanmıyordu; işten çıkarılan bir çalışan sekiz saat daha tam yetkiyle
  çalışabiliyordu. Kullanıcının varlığı, etkinliği ve rolü artık her istekte
  veritabanından okunuyor.

### Geliştirme

- Test sayısı 41'den 79'a çıktı. Yeni testler adres denetimini ve yetki
  süzgecini kapsıyor.
- **Sürekli entegrasyon artık sessizce yeşil kalamıyor.** Veritabanı
  gerektiren testler, SQL Server'a ulaşılamadığında atlanıyordu; bu davranış
  geliştirme makinesinde doğru ama CI'da tehlikeliydi: veritabanı servisi ayağa
  kalkmadığında bütün para yolu testleri hiç koşmadığı halde boru hattı yeşil
  görünüyordu. CI ortamında artık hata veriyor.
- **Kabuk betikleri için satır sonu LF'e sabitlendi.** Depo Windows'ta
  klonlandığında betikler CRLF olarak diske yazılıyor ve Linux konteynerinde
  `bad interpreter` hatasıyla çalışmıyordu. Hata yalnızca yeni klonlanan
  makinelerde ortaya çıktığı için geliştirme makinesinde hiç görünmemişti.

### Belgeler

- README koda göre baştan gözden geçirildi. Önceki hali var olmayan bir
  `veritabani.sql` dosyasını çalıştırmayı söylüyor, Docker'dan hiç söz
  etmiyor, bağlantı bilgisinin `appsettings.json` içinde olduğunu yazıyor ve
  şifrelerin SHA-256 ile saklandığını söylüyordu; hiçbiri doğru değildi.
- İşletme kılavuzundaki servis tablosu, bir kez çalışıp biten yeni kurulum
  servisini "çökmüş" sayacak biçimdeydi; yanlış alarm vermemesi için açıklama
  eklendi.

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
