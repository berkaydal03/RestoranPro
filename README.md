# Restoran Yönetim Sistemi

Bir restoranın günlük operasyonunu uçtan uca yöneten web uygulaması. Rezervasyon alımından
adisyon açılışına, stok tüketiminden bordro hesabına kadar zincirin tamamı bağlantılıdır:
sipariş girildiğinde reçeteye göre stok düşer, gün sonunda ciro ve gider üzerinden net kâr
raporlanır.

Proje bir staj çalışması olarak, terminal uygulamasından başlayıp katmanlı mimariye,
oradan Web API ve veritabanı tabanlı çok kullanıcılı bir sisteme kadar aşamalı olarak
geliştirilmiştir.

---

## Kullanılan Teknolojiler

| Katman | Teknoloji |
|---|---|
| Dil / Çalışma zamanı | C# / .NET 9 |
| Backend | ASP.NET Core Web API |
| Veri erişimi | ADO.NET (`Microsoft.Data.SqlClient`) |
| Veritabanı | MS SQL Server Express |
| Frontend | HTML, CSS, JavaScript (fetch API) |
| Tarayıcı otomasyonu | Microsoft Playwright |
| API dokümantasyonu | Swagger / Swashbuckle |
| Oturum yönetimi | ASP.NET Core Session (oturum verisi veritabanında) |
| Şema göçü | DbUp |
| Kayıt (log) | Serilog |
| Test | xUnit |
| Dağıtım | Docker / Docker Compose |
| HTTPS / ters vekil | Caddy |

ORM kullanılmamıştır; tüm sorgular parametreli ADO.NET komutlarıyla yazılmıştır.

---

## Mimari

Uygulama beş katmana ayrılmıştır. Her katman yalnızca kendi sorumluluğunu taşır.

```
Frontend (wwwroot)
    │  fetch / JSON
    ▼
Controllers          → HTTP uçları, doğrulama, yetki, HTTP durum kodları
    ▼
Servisler            → iş kuralları (masa atama, personel ihtiyacı, kazıma, denetim)
    ▼
Depolar              → veri erişimi, SQL, transaction, kilitleme
    ▼
MS SQL Server        → tablolar, indeksler, tetikleyici, saklı yordam
```

**Altyapı** katmanı bu zincirin dışında yatay hizmet verir: global hata yakalama,
şifre özetleme, yetki denetimi, CSRF koruması, açılıştaki şema göçü ve sağlık kontrolü.

İş kuralları terminal veya frontend koduna gömülmez. Aynı servisler hem API hem de
(geliştirmenin ilk aşamasındaki) terminal arayüzü tarafından kullanılabilecek şekilde
yazılmıştır.

---

## Modüller

### Rezervasyon
- Rezervasyon oluşturma, listeleme, detay görüntüleme
- Kişi sayısına uygun **en küçük kapasiteli masanın** otomatik atanması
- Kullanıcı isterse masayı listeden kendisi seçebilir (esnek atama)
- Saat çakışması kontrolü — bir masa aynı saat aralığında iki rezervasyona verilemez
- Uygun masa yoksa **alternatif saat önerisi** (istenen saate en yakın müsait dilimler)
- Tarih aralığı ve duruma göre filtreleme, hafta bazlı gezinme
- Rezervasyon kaynağı takibi (telefon, web, yürüyerek gelen, uygulama, sosyal medya)
- Altı durumlu yaşam döngüsü: Beklemede, Onaylandı, Müşteri Geldi, Tamamlandı,
  İptal Edildi, Müşteri Gelmedi

### Masa
- Masa tanımlama, güncelleme, aktif/pasif yönetimi
- Bölüm bazlı gruplama (Salon, Teras, Özel Alan)
- Masa haritası — bölümlere göre görsel yerleşim
- Gelecek tarihli rezervasyonu olan masa pasife alınamaz

### Kasiyer / Adisyon
Sistemin operasyonel merkezi. Sol panelde canlı masa durumu, sağ panelde seçili
masanın adisyonu.

- Rezervasyonlu veya rezervasyonsuz (walk-in) adisyon açma
- **Masa birleştirme** — kalabalık gruplar için birden fazla masayı tek adisyona bağlama
- Sipariş kalemi ekleme; kalem eklendiğinde reçeteye göre **stok otomatik düşer**
- Kalem iptalinde malzeme stoğa geri yüklenir
- Kısmi ödeme desteği (nakit, kredi kartı, yemek kartı, diğer)
- Ödeme tamamlanmadan hesap kapatılamaz
- Adisyon açılışında rezervasyon "Müşteri Geldi", kapanışında "Tamamlandı" olur
- Masa kartlarında oturma süresi renk kodlu (90 dk sonra turuncu, 150 dk sonra kırmızı)
- Gün sonu kasa özeti, ödeme tipi dağılımı, en çok satan ürünler

### Menü ve Reçete
- Menü ürünü tanımlama (kategori, satış fiyatı, hazırlama süresi, açıklama)
- Reçete tanımlama — her ürünün hangi stok malzemesinden ne kadar kullandığı
- Malzeme fiyatlarından **otomatik maliyet ve kâr marjı** hesabı
- "Stokla kaç porsiyon üretilebilir" hesabı (en kısıtlı malzemeye göre)
- Kârlılık analizi — en düşük marjlı ürün en üstte, zararına satılanlar işaretli
- Üretim planı — "50 lahmacun + 30 pide" için toplam malzeme ihtiyacı ve maliyeti

### Stok
- Ürün tanımlama (kategori, birim, kritik seviye, birim fiyat, tedarikçi)
- Dört hareket tipi: **Giriş**, **Çıkış**, **Zayi**, **Sayım**
- Her hareket için önceki ve sonraki miktar saklanır — denetlenebilir geçmiş
- Negatif stoğa düşüş engellenir
- Kritik seviye altındaki ürünler için uyarı
- Zayi raporu — dönem bazlı kayıp tutarı ve ürün dağılımı
- Malzeme ihtiyacı tahmini — geçmiş tüketim oranından gelecek rezervasyonlara projeksiyon
- Adet/paket/kutu birimlerinde ondalık miktar girişi engellenir
- Tedarikçi yönetimi

### Personel
- Personel tanımlama, görev ve çalışma durumu yönetimi
- Ücret tanımı (günlük / aylık)
- Haftalık çalışma programı — gün ve vardiya bazlı planlama
- Vardiya bazlı yoğunluk analizi: sabah/akşam ayrı ayrı rezervasyon ve müşteri sayısı
- Kadro yeterliliği kontrolü — eksik garson/komi/mutfak/karşılama/kasa uyarısı
- Akıllı doldurma — en sakin günleri izin, yoğun vardiyaları dolu tutan dağıtım
- Geçmiş günlerin programı salt okunur

### Puantaj ve Bordro
- Günlük giriş/çıkış kaydı, elle düzeltme imkânı
- Haftalık programla karşılaştırma: planlanan ve gerçekleşen saat, fark
- Geç kalma tespiti (planlı vardiya başlangıcına göre, 15 dk tolerans)
- Durum sınıflandırması: Tamamlandı, Çalışıyor, Geç Geldi, Gelmedi, İzinli,
  İzinde Çalıştı, Plansız Çalıştı
- Dönem raporu — çalışılan gün, toplam saat, geç kalma ve gelmeme sayısı
- Bordro hesabı — günlük ve aylık ücretliler **ayrı ayrı** hesaplanır ve ayrı
  tablolarda gösterilir
- **Bordroyu gidere aktarma** — her grup için ayrı buton, ayrı gider kaydı.
  Günlük ve aylık hak ediş tek kalemde birleştirilmez
- Mükerrer aktarım koruması: aynı dönem + aynı ücret tipi tekrar aktarılmak istenirse
  önceki aktarımın tarihi, tutarı ve aktaranı gösterilerek onay istenir. Günlük ve
  aylık aktarımlar birbirinden bağımsızdır

### Finans
- Gider kaydı (personel, kira, elektrik, su, doğal gaz, internet, malzeme, bakım,
  vergi, diğer)
- Sabit / değişken gider ayrımı
- **Kâr / zarar analizi**: ciro − malzeme maliyeti = brüt kâr; brüt kâr − gider = net kâr
- Brüt ve net marj, ortalama fiş, günlük ortalama ciro
- Gider kategorisi dağılımı ve oranları
- Günlük ciro trendi grafiği
- Hazır dönem seçimi (bugün, bu hafta, bu ay, geçen ay)

### Yönetim Raporları
- Seçilen tarih aralığı için toplam rezervasyon, müşteri, iptal, aktif masa sayısı
- Personel ihtiyacı hesabı
- Saatlere göre rezervasyon dağılımı (aktif ve iptal ayrı grafikler)
- Menü kârlılık analizi
- Rezervasyon kaynağı raporu — hangi kanal kaç rezervasyon getiriyor, iptal oranı ne

### Kullanıcı Yönetimi
- Rol bazlı kullanıcı oluşturma
- Kullanıcı listesi, aktif/pasif yönetimi
- Kendi hesabını pasife alma engeli

### Menü İçe Aktarım (Playwright)
Bkz. [Menü İçe Aktarım Modülü](#menü-içe-aktarım-modülü) bölümü.

---

## Roller ve Yetkiler

| Sayfa / İşlem | Admin | Kasiyer | Muhasebe | İK |
|---|:---:|:---:|:---:|:---:|
| Kasiyer ekranı | ✔ | ✔ | ✔ | — |
| Rezervasyon oluşturma / listeleme | ✔ | ✔ | ✔ | — |
| Masalar / Masa haritası | ✔ | ✔ | ✔ | — |
| Menü ve reçete görüntüleme | ✔ | ✔ | ✔ | — |
| Menü ürünü tanımlama / reçete yazma | ✔ | — | ✔ | — |
| Stok görüntüleme ve hareket girişi | ✔ | ✔ | ✔ | — |
| Stok ürünü tanımlama | ✔ | — | ✔ | — |
| Personeller | ✔ | — | ✔ | ✔ |
| Haftalık program | ✔ | — | — | ✔ |
| Puantaj | ✔ | — | ✔ | ✔ |
| Bordro | ✔ | — | ✔ | — |
| Giderler | ✔ | — | ✔ | — |
| Yönetim raporları | ✔ | — | ✔ | — |
| Kullanıcı yönetimi | ✔ | — | — | — |
| Menü içe aktarım | ✔ | — | — | — |

Yetki denetimi iki katmanlı çalışır. Frontend tarafında `oturum.js` menüyü ve ana sayfa
kutularını role göre filtreler, yetkisiz sayfaya girilirse uyarı gösterip yönlendirir.
Backend tarafında `YetkiKontrol` özniteliği her uç için bağımsız kontrol yapar — adres
çubuğundan veya Swagger üzerinden erişim denemesi de engellenir.

---

## Klasör Yapısı

```
RestoranPro/
├── Controllers/                 API uçları
│   ├── GirisController.cs           oturum, kullanıcı yönetimi
│   ├── MasaController.cs            masa, uygun masa, alternatif saat, masa durumu
│   ├── RezervasyonController.cs     rezervasyon CRUD, durum, iptal
│   ├── PersonelController.cs        personel, haftalık program, yoğunluk
│   ├── AdisyonController.cs         adisyon, sipariş, ödeme, masa birleştirme
│   ├── MenuController.cs            menü, reçete, maliyet, üretim planı
│   ├── StokController.cs            ürün, hareket, kritik, zayi, tahmin
│   ├── PuantajController.cs         puantaj, dönem raporu, bordro
│   ├── FinansController.cs          gider, kâr/zarar, ciro trendi
│   ├── RaporController.cs           günlük özet, personel ihtiyacı, kaynak raporu
│   └── IceAktarimController.cs      menü keşif, kazıma, aktarım
│
├── Servisler/                   iş kuralları
│   ├── RezervasyonServisi.cs
│   ├── PersonelHesaplamaBotu.cs
│   ├── AuditServisi.cs
│   ├── MenuKesifServisi.cs
│   ├── MenuKazimaServisi.cs
│   ├── MenuIceAktarimServisi.cs
│   └── Kazima/
│       ├── IMenuSaglayici.cs        sağlayıcı sözleşmesi
│       ├── FineDineSaglayici.cs
│       └── GenelJsonSaglayici.cs
│
├── Depolar/                     veri erişimi — modül başına bir depo sınıfı
│
├── Altyapi/                     yatay hizmetler
│   ├── HataYakalayici.cs            global hata yakalama middleware
│   ├── CsrfKorumasi.cs              CSRF token üretimi ve doğrulaması
│   ├── YetkiKontrol.cs              rol bazlı yetki özniteliği
│   ├── SifreAraci.cs                PBKDF2 şifre özetleme ve doğrulama
│   ├── IlkYoneticiKurulumu.cs       boş kuruluma ilk Admin hesabı
│   ├── VeritabaniAyarlari.cs        bağlantı bilgisinin tek kaynağı
│   ├── VeritabaniGocu.cs            açılışta şema göçü (DbUp)
│   ├── VeritabaniSaglikKontrolu.cs  /saglik ucunun veritabanı sınaması
│   └── SqlXmlDeposu.cs              şifreleme anahtarlarının veritabanında saklanması
│
├── Models/                      veri modelleri ve istek nesneleri (DTO)
├── Migrations/                  numaralı şema betikleri (assembly içine gömülür)
├── Veri/                        örnek menü ve reçete verisi
├── Testler/                     xUnit testleri (ayrı proje)
├── betikler/                    veritabanı kurulumu, yedek ve geri yükleme betikleri
│
├── wwwroot/                     frontend
│   ├── login.html                   giriş
│   ├── index.html                   ana sayfa
│   ├── kasiyer.html                 kasiyer / adisyon ekranı
│   ├── ...                          rezervasyon, masa, menü, stok, personel,
│   │                                puantaj, gider ve yönetim ekranları
│   ├── stil.css                     tüm sayfaların ortak stili
│   ├── toast.js                     bildirim, popup, onay, ekran kilidi
│   ├── guvenlik.js                  XSS kaçışlama + CSRF token'ının isteklere eklenmesi
│   └── oturum.js                    oturum kontrolü, menü üretimi, yetki filtresi
│
├── Dockerfile                   uygulama imajı (iki aşamalı derleme)
├── docker-compose.yml           veritabanı, kurulum, uygulama, vekil, yedekleyici
├── Caddyfile                    ters vekil ve HTTPS ayarı
├── .env.ornek                   ortam değişkenleri örneği (şifreler)
├── appsettings.json             modül ayarları — bağlantı bilgisi BURADA DEĞİLDİR
├── ISLETME.md                   kurulum sonrası işletme kılavuzu
├── SURUM.md                     sürüm geçmişi
└── Program.cs                   servis kayıtları, middleware zinciri
```

Üst menü tek yerden (`oturum.js` içindeki `menuYapisi`) üretilir ve gruplandırılmış açılır
menü olarak render edilir. Yeni bir sayfa eklendiğinde on beş HTML dosyası tek tek
düzenlenmez; menü tanımına bir satır eklenmesi yeterlidir.

---

## Veritabanı

### Tablolar

| Tablo | İçerik |
|---|---|
| `Masalar` | masa no, kapasite, bölüm, aktiflik |
| `Musteriler` | ad soyad, telefon (telefona göre tekilleştirilir) |
| `Rezervasyonlar` | müşteri ve masa ilişkisi, zaman, kişi sayısı, durum, kaynak |
| `RezervasyonlarArsiv` | arşivlenmiş eski rezervasyonlar |
| `Personeller` | personel no, ad soyad, görev, çalışma durumu, ücret tipi ve tutarı |
| `HaftalikProgram` | hafta başlangıcı ve personel bazında yedi günlük vardiya |
| `Puantaj` | günlük giriş/çıkış, planlanan vardiya |
| `Kullanicilar` | kullanıcı adı, şifre özeti, rol, aktiflik |
| `AuditLog` | işlem geçmişi |
| `Tedarikciler` | tedarikçi bilgisi |
| `Urunler` | stok ürünü, birim, mevcut miktar, kritik seviye, birim fiyat |
| `StokHareketleri` | hareket tipi, miktar, önceki ve sonraki miktar, kullanıcı, açıklama |
| `MenuUrunleri` | satılan ürün, kategori, satış fiyatı, hazırlama süresi |
| `Receteler` | menü ürünü ↔ stok ürünü ilişkisi ve miktar |
| `Adisyonlar` | masa, rezervasyon, kişi sayısı, açılış/kapanış, tutar, ödenen |
| `AdisyonMasalari` | adisyon ↔ masa ilişkisi (masa birleştirme) |
| `AdisyonKalemleri` | sipariş kalemi, adet, satış anındaki birim fiyat |
| `Odemeler` | tahsilat kaydı, ödeme tipi |
| `Giderler` | tarih, kategori, tutar, sabit/değişken |
| `BordroAktarimlari` | hangi dönemin hangi ücret tipi bordrosu ne zaman gidere aktarıldı |

### Veritabanı seviyesi kurallar

**Tetikleyici — `TR_Rezervasyon_CakismaKontrol`**
Aynı masaya çakışan saat aralığında ikinci bir rezervasyon eklenmesini veya
güncellenmesini fiziksel olarak engeller. Uygulama katmanında bir hata olsa bile
çakışan kayıt veritabanına giremez. Son savunma hattıdır.

**Saklı yordam — `sp_RezervasyonArsivle`**
Belirtilen günden eski ve tamamlanmış/iptal edilmiş/gelmemiş rezervasyonları arşiv
tablosuna taşır. Kopyalama ve silme tek transaction içinde yapılır.

**Kısıtlar**
`UNIQUE` kısıtlarıyla masa numarası, personel numarası, ürün kodu, menü kodu, rezervasyon
numarası tekilliği; bir personelin bir haftada tek program satırı; bir günde tek puantaj
kaydı; bir reçetede aynı malzemenin tek kez bulunması garanti edilir.

**İndeksler**
```
IX_Rez_Masa_Zaman        (MasaId, RezZaman) INCLUDE (RezDurum) WHERE MasaId IS NOT NULL
IX_Rez_Zaman             (RezZaman) INCLUDE (RezDurum, KisiSayisi, MasaId)
IX_Rez_Durum             (RezDurum, RezZaman)
IX_Rez_Kaynak            (Kaynak, RezZaman)
IX_Audit_Tarih           (Tarih DESC)
IX_Urun_Kategori         (Kategori, Aktiflik)
IX_Hareket_Urun_Tarih    (UrunId, Tarih DESC)
IX_Adisyon_Masa_Durum    (MasaId, Durum)
IX_Kalem_Adisyon         (AdisyonId, IptalEdildi)
IX_Gider_Tarih           (Tarih DESC)
IX_Puantaj_Personel      (PersonelNo, Tarih DESC)
```

`INCLUDE` ile kapsayıcı indeks kullanılarak sık çalışan sorguların tabloya hiç gitmemesi
sağlanmıştır. Rezervasyon indeksi filtrelenmiştir — masası olmayan (iptal edilmiş)
kayıtlar indekste yer kaplamaz.

---

## Teknik Yaklaşımlar

### Eşzamanlılık

Aynı anda birden fazla terminalden işlem yapılan bir ortam varsayılmıştır. İki kasiyerin
aynı masaya aynı saatte rezervasyon yapması veya aynı ürünün stoğunu aynı anda düşürmesi
gibi yarış koşulları dört katmanda ele alınmıştır:

1. **`Serializable` transaction** — kontrol ve kayıt tek atomik işlem içindedir. Eskiden
   ayrı olan "uygun mu?" ve "kaydet" adımları arasındaki boşluk kapatılmıştır.
2. **`WITH (UPDLOCK, HOLDLOCK)`** — kontrol sırasında ilgili satırlar ve aralık kilitlenir.
   `HOLDLOCK` aralık kilidi sağladığı için başka bir işlem araya yeni kayıt ekleyemez
   (hayalet okuma engellenir).
3. **Tetikleyici** — uygulama katmanı atlanırsa bile veritabanı çakışmayı reddeder.
4. **Kilit zaman aşımı ve deadlock yakalama** — `SET LOCK_TIMEOUT` ile sınırsız bekleme
   önlenir; `1205` (deadlock) ve `1222` (kilit zaman aşımı) hata kodları yakalanıp
   kullanıcıya anlaşılır mesaj döndürülür.

Aynı yaklaşım stok hareketlerinde, adisyon açılışında ve masa birleştirmede de
uygulanmıştır.

### Performans

Veri hacminin milyonlara ulaşacağı varsayımıyla tasarlanmıştır.

- **Filtreleme veritabanında yapılır.** Uygun masa bulma, özet hesapları ve saatlik
  dağılım gibi işlemler bellekte LINQ ile değil, `NOT EXISTS` / `GROUP BY` ile SQL
  tarafında çözülür. Hiçbir uçta tüm tablo belleğe çekilmez.
- **Sayfalama** — rezervasyon, stok ürünü, stok hareketi, adisyon, gider ve audit
  listelerinde `OFFSET ... FETCH NEXT` kullanılır. Sayfa boyutu üst sınırla korunur
  (200), adres çubuğundan aşırı istek gönderilemez.
- **Toplu hesap tek sorguda** — koşullu toplama (`SUM(CASE WHEN ...)`) ile üç ayrı
  sayım tek sorguda alınır.
- **Arşivleme** — eski rezervasyonlar ayrı tabloya taşınarak aktif tablo küçük tutulur.

### Denetim İzi (Audit Log)

Tüm veri değiştiren işlemler `AuditLog` tablosuna yazılır: tarih, kullanıcı adı, rol,
işlem tipi, varlık, kayıt numarası ve açıklama. Güncellemelerde eski ve yeni değer
birlikte kaydedilir:

```
Guncelleme · Rezervasyon · R-42 · Durum: Beklemede → Onaylandi
Cikis      · Stok        · U-003 · Un · 1,5 kg · 48,5 → 47
Odeme      · Adisyon     · A-17 · 340,00 ₺ Nakit ödeme alındı. Kalan: 0,00 ₺
```

Stok hareketlerinin açıklamasında kaynak adisyon ve masa bilgisi tutulur
(`R-12 · M-08 · A-15 siparişi`), böylece bir malzemenin hangi siparişle tükendiği
geriye dönük izlenebilir.

Log arayüzde gösterilmez; denetim amaçlı olarak yalnızca veritabanında tutulur.

### Global Hata Yönetimi

Her metotta `try-catch` tekrarı yerine `HataYakalayici` middleware'i istek zincirinin
başında durur. Beklenmeyen bir hata oluşursa yakalar, günlüğe yazar ve kullanıcıya
anlaşılır bir mesajla HTTP 500 döndürür — uygulama çökmez, teknik ayrıntı sızmaz.

İş kuralı ihlalleri bundan ayrı tutulmuştur: bunlar `InvalidOperationException` olarak
fırlatılır ve controller'da yakalanıp uygun HTTP durum koduna çevrilir
(çakışma → 409, geçersiz istek → 400, bulunamadı → 404).

### Kimlik Doğrulama ve Güvenlik

**Şifre saklama.** Şifreler PBKDF2-HMAC-SHA256 ile, rastgele tuz ve 600.000 tur
kullanılarak özetlenir (`Altyapi/SifreAraci.cs`). Hiçbir yerde düz metin tutulmaz ve API
cevaplarında şifre özeti dışarı çıkarılmaz. Tur sayısı özetin içinde saklandığı için
ileride artırıldığında eski özetler doğrulanabilir kalır. Sistem daha önce tuzsuz
SHA-256 kullanıyordu; o biçimdeki özetler doğrulanmaya devam eder ve kullanıcı doğru
şifreyle giriş yaptığı anda sessizce PBKDF2'ye yükseltilir, kimsenin şifresini
sıfırlaması gerekmez.

**Oturum.** Oturum bilgisi sunucu tarafında tutulur ve süreç belleğinde değil
veritabanındadır; uygulama yeniden başladığında oturumlar düşmez. Sekiz saatlik zaman
aşımı bir vardiya boyunca oturumun düşmemesi için seçilmiştir. Çerezleri şifreleyen
anahtarlar da veritabanında saklanır (`Altyapi/SqlXmlDeposu.cs`), böylece her
güncellemede herkes sistemden atılmaz.

**Çerezler.** Oturum çerezi `HttpOnly` ve `SameSite=Strict` işaretlidir; ters vekil
arkasında ayrıca `Secure` olur.

**CSRF.** `SameSite=Strict` ilk savunmadır. İkinci katman olarak güvensiz her istekte
(`POST`/`PUT`/`DELETE`/`PATCH`) sunucunun ürettiği bir token'ın `X-CSRF-TOKEN`
başlığında gelmesi şart koşulur (`Altyapi/CsrfKorumasi.cs`). Token istemciye
JavaScript'in okuyabildiği bir çerezle verilir ve `wwwroot/guvenlik.js` içinde `fetch`
sarmalanarak tüm isteklere otomatik eklenir.

**XSS.** Arayüz tabloları `innerHTML` ile kurulduğu için kullanıcıdan gelen her metin
bağlamına göre kaçışlanır: `guvenli()` HTML metin/öznitelik, `guvenliJs()` öznitelik
içindeki JavaScript, `guvenliUrl()` ise URL bağlamı içindir.

**Kaba kuvvet.** Giriş ucunda IP başına 5 dakikada 10 deneme sınırı vardır.

**Yetki tazeliği.** Kullanıcının varlığı, etkinliği ve rolü her istekte
veritabanından okunur (`Altyapi/YetkiKontrol.cs`); oturumdaki kopyaya güvenilmez.
Böylece pasife alınan bir hesabın açık oturumu anında geçersizleşir ve rolü
düşürülen bir kullanıcı eski yetkisini oturumu boyunca taşımaz. Bu, istek başına
`Kullanicilar` tablosuna birincil anahtar üzerinden tek bir okuma maliyetindedir.

**Veritabanı yetkisi.** Uygulama veritabanına `sa` ile DEĞİL, yalnızca kendi
veritabanının sahibi olan ayrı bir hesapla bağlanır. Uygulamada bulunacak bir açık
sunucunun tamamını değil yalnızca bu veritabanını etkiler. Hesabı `veritabani-kurulum`
servisi oluşturur (`betikler/veritabani-kurulum.sh`).

**SSRF.** Menü içe aktarım modülü tarayıcıyı sunucunun içinde çalıştırdığı için, açacağı
adresler önceden denetlenir: yalnızca `http`/`https` ve yalnızca genel internet adresleri
kabul edilir (`Altyapi/DisAdresDogrulayici.cs`). Ayrıntı için
[Adres kısıtı](#adres-kısıtı) bölümüne bakın.

**Swagger** yalnızca Development ortamında açıktır; üretimde API yüzeyi dışarıya
haritalanmaz.

### Kullanıcı Deneyimi

- **Toast bildirimleri** — her işlem sonucu için yeni bir bildirim üretilir (başarılı
  yeşil, hatalı kırmızı) ve üç saniye sonra kaybolur. Aynı hata tekrarlandığında
  kullanıcı yeni bir bildirim gördüğü için mesajın eski mi yeni mi olduğunu ayırt eder.
- **Kalıcı popup** — rezervasyon oluşturma gibi müşteriye iletilmesi gereken bilgiler
  (rezervasyon numarası, masa) kendiliğinden kapanmayan pencerede gösterilir.
- **Onay istemi** — iptal, silme ve bordro aktarımı gibi geri dönüşü zor işlemlerde
  açıklamalı onay penceresi çıkar.
- **Ekran kilidi** — istek sürerken arka plan bulanıklaştırılır ve etkileşim engellenir;
  çift gönderim riski ortadan kalkar.
- **Hatalı alan vurgusu** — doğrulama hatasında ilgili alan kırmızıya döner, hafifçe
  sarsılır ve imleç oraya taşınır.
- **Gecikmeli arama** — arama kutularında her tuş vuruşunda istek atılmaz, kullanıcı
  yazmayı bıraktıktan 400 ms sonra tek istek gider.

---

## Kurulum

İki kurulum yolu vardır: **Docker** (müşteriye kurulum ve üretim) ve **geliştirme
makinesi** (kod üzerinde çalışmak için).

### Docker ile kurulum — önerilen

Gereken tek şey Docker Desktop (Windows/macOS) ya da Docker Engine (Linux). .NET SDK,
SQL Server ve SSMS kurmaya gerek yoktur.

```bash
cp .env.ornek .env
```

`.env` dosyasını açıp en az şu üç değeri değiştirin:

| Değişken | Ne işe yarar |
|---|---|
| `SA_SIFRE` | SQL Server yönetici şifresi. Yalnızca kurulum, yedekleme ve geri yükleme kullanır. |
| `UYGULAMA_DB_SIFRE` | Uygulamanın veritabanı hesabının şifresi. |
| `ILK_YONETICI_SIFRE` | Sisteme ilk girecek Admin hesabının şifresi (en az 8 karakter). |

Sonra:

```bash
docker compose up -d
```

Beş servis ayağa kalkar:

| Servis | Görevi |
|---|---|
| `veritabani` | SQL Server 2022 Express |
| `veritabani-kurulum` | Veritabanını ve uygulamanın yetkisi sınırlı hesabını oluşturur, sonra biter |
| `uygulama` | ASP.NET Core uygulaması — dışarıya doğrudan açık değildir |
| `vekil` | Caddy ters vekili — HTTPS sonlandırma ve sertifika yönetimi |
| `yedekleyici` | Her gece otomatik yedek alır ve makine dışına kopyalar |

Şema göçleri ve ilk yönetici hesabı uygulama açılırken kendiliğinden uygulanır; elle SQL
çalıştırmak gerekmez.

| Adres | İçerik |
|---|---|
| `https://localhost` | uygulama (giriş ekranına yönlendirir) |
| `https://localhost/saglik` | sağlık kontrolü — `Healthy` / `Unhealthy` |

Gerçek bir alan adıyla yayına alma, yedekten dönme ve günlük kontroller için
[ISLETME.md](ISLETME.md) dosyasına bakın.

### Geliştirme makinesinde çalıştırma

**Gereksinimler:** .NET 9 SDK, MS SQL Server (Express yeterli), Visual Studio 2022 ya da
`dotnet` CLI.

Bağlantı bilgisini örnek dosyadan kopyalayıp kendi sunucunuza göre düzenleyin:

```bash
cp appsettings.Development.ornek.json appsettings.Development.json
```

Bu dosya `.gitignore` içindedir, depoya gitmez. `appsettings.json` içinde bağlantı
bilgisi **bulunmaz**: üretimde ortam değişkeninden, geliştirmede bu dosyadan gelir.
Sunucu adını SSMS bağlantı ekranında görebilirsiniz.

Veritabanını elle kurmanız gerekmez. Uygulama açılışta veritabanı yoksa oluşturur,
ardından `Migrations/` klasöründeki numaralı betikleri sırayla uygular ve uygulanmışları
atlar.

```bash
dotnet run
```

| Adres | İçerik |
|---|---|
| `https://localhost:7235` | uygulama |
| `https://localhost:7235/swagger` | API dokümantasyonu ve test arayüzü (yalnızca Development) |

Frontend backend ile aynı projede, `wwwroot` klasöründe barındırılır; ayrı bir sunucu
çalıştırmaya gerek yoktur.

### İlk kullanıcı

**Docker kurulumunda** ilk Admin hesabı `.env` içindeki `ILK_YONETICI_*` değerlerinden
otomatik oluşturulur. Bu adım yalnızca kullanıcı tablosu bomboşken çalışır; sonraki
açılışlarda kendiliğinden atlanır.

**Geliştirme ortamında** Swagger üzerinden `POST /api/giris/kurulum` ucu bir kez
çağrılarak dört rol için başlangıç kullanıcıları oluşturulabilir. Bu uç sabit şifreler
kullandığı ve oturum aramadığı için **yalnızca Development ortamında çalışır**; başka bir
ortamda `404` döner.

Sonraki kullanıcılar Kullanıcı Yönetimi ekranından oluşturulur.

### Testler

```bash
dotnet test
```

Para yollarını sınayan testler gerçek bir SQL Server ister; adresi `TEST_BAGLANTI` ortam
değişkeninden okunur, verilmezse yerel `.\SQLEXPRESS` denenir. Testler geçici ve
benzersiz adlı bir veritabanı oluşturup uygulamanın kendi göç betiklerini çalıştırır,
bitince siler.

SQL Server bulunmayan bir geliştirme makinesinde bu testler çökmek yerine **atlanır**.
`CI` ortam değişkeni tanımlıysa (GitHub Actions bunu kendiliğinden yapar) atlanmaz,
**hata verir**: sürekli entegrasyonda veritabanının ayağa kalkmaması bir atlama sebebi
değil bulgudur — sessizce atlansaydı bütün para yolu testleri hiç koşmadığı halde boru
hattı yeşil kalırdı.

### Playwright tarayıcısı (isteğe bağlı)

Menü içe aktarım modülünü kullanacaksanız, projeyi bir kez derledikten sonra:

```
pwsh bin/Debug/net9.0/playwright.ps1 install chromium
```

PowerShell kurulu değilse önce `dotnet tool install --global PowerShell` çalıştırın. Bu
adım yalnızca içe aktarım modülü içindir; sistemin geri kalanı Playwright olmadan
çalışır. Docker imajında tarayıcı kurulu olmadığı için modül orada varsayılan olarak
kapalıdır (`MenuIceAktarim__Etkin: "false"`).

---

## Menü İçe Aktarım Modülü

Dış bir kaynaktaki menü verisini tarayıcı otomasyonuyla okuyup sisteme aktaran modül.

### Neden tarayıcı otomasyonu

Hedef sayfalar içeriği JavaScript ile oluşturur. Doğrudan HTTP isteğiyle alınan HTML
boş gelir — menü sonradan çizilir. Playwright gerçek bir tarayıcı çalıştırdığı için bu
içeriği görebilir. Ayrıca sayfanın arka planda yaptığı ağ isteklerini dinleyerek menü
verisini **DOM ayıklamadan**, doğrudan kaynağından JSON olarak almak mümkün olur; bu
yöntem sayfa tasarımı değişikliklerine karşı çok daha dayanıklıdır.

### Sağlayıcı mimarisi

Modül tek bir kaynağa bağlı değildir. `IMenuSaglayici` arayüzü ortak sözleşmeyi tanımlar:

```csharp
public interface IMenuSaglayici
{
    string Ad { get; }
    bool AdresiTaniyorMu(string adres);
    bool CevabiTaniyorMu(YakalananCevap cevap);
    List<CekilenUrun> Ayikla(YakalananCevap cevap, KazimaBaglami baglam);
}
```

Tarayıcı yönetimi, gezinme, ağ yakalama, dosya kaydetme ve içe aktarma gibi ortak işler
`MenuKazimaServisi` içinde tek yerde toplanmıştır. Sağlayıcılar yalnızca "bu veriyi nasıl
okurum" sorusuyla ilgilenir.

Motor sağlayıcıyı iki aşamada seçer: önce hedef adresi tanıyan sağlayıcılar denenir,
bulunamazsa yakalanan cevapların içeriğine göre eşleşme aranır.

**Mevcut sağlayıcılar**

| Sağlayıcı | Kapsam |
|---|---|
| `FineDineSaglayici` | FineDine altyapısını kullanan dijital menüler; çok dilli ad ve açıklama, çok para birimli fiyat, porsiyon varyantları desteklenir |
| `GenelJsonSaglayici` | Basit JSON API'leri; alan eşlemesi yapılandırmadan okunur, kod değişikliği gerekmez |

**Yeni bir kaynak eklemek**

- *Aynı altyapı ise:* yalnızca yapılandırmadaki hedef adres değiştirilir.
- *Basit bir JSON API'si ise:* kod yazılmaz, `GenelEsleme` bölümüne alan adları verilir.
- *Farklı bir yapı ise:* `IMenuSaglayici`'yi uygulayan tek bir sınıf yazılır ve sağlayıcı
  listesine eklenir. Motor, gezinme, aktarma katmanlarına dokunulmaz.

### Yapılandırma

Hedef adresler koda gömülmez, yapılandırmadan okunur:

```json
"MenuIceAktarim": {
  "Etkin": true,
  "HedefAdres": "",
  "GezinmeAdimlari": [],
  "TarayiciGorunur": true,
  "BeklemeSuresiMs": 6000,
  "CiktiKlasoru": "iceaktarim",
  "GenelEsleme": {
    "CevapAnahtari": "",
    "DiziYolu": "",
    "AdAlani": "name",
    "AciklamaAlani": "description",
    "FiyatAlani": "price",
    "KategoriAlani": "category"
  }
}
```

| Ayar | Açıklama |
|---|---|
| `Etkin` | modülün açık/kapalı durumu |
| `HedefAdres` | menü verisinin bulunduğu sayfa |
| `GezinmeAdimlari` | hedefe ulaşmadan önce sırayla gezilecek sayfalar |
| `TarayiciGorunur` | `true` ise tarayıcı penceresi görünür çalışır |
| `BeklemeSuresiMs` | içeriğin yüklenmesi için beklenecek süre |
| `CiktiKlasoru` | ham veri, ayıklanan veri, ekran görüntüsü ve raporun yazılacağı klasör |
| `GenelEsleme` | `GenelJsonSaglayici` için alan eşlemesi |

Yerel geliştirme ayarları `appsettings.Development.json` dosyasına yazılır. Bu dosya ve
çıktı klasörü `.gitignore` içindedir; depoya gitmez.

### Uçlar

| Uç | İşlev |
|---|---|
| `GET /api/ice-aktarim/ayarlar` | modül durumu ve kayıtlı sağlayıcılar |
| `POST /api/ice-aktarim/kesif` | keşif — sayfa yapısını, ağ isteklerini ve CSS sınıflarını dosyaya döker |
| `POST /api/ice-aktarim/cek` | kazıma — veriyi ayıklar, önizleme döndürür (veritabanına yazmaz) |
| `POST /api/ice-aktarim/aktar` | ayıklanan listeyi menüye kaydeder |

Çekme ve aktarma bilinçli olarak ayrılmıştır: veri önce önizlenir, doğrulanır, sonra
aktarılır. Aktarımda aynı isimli ürünler atlanabilir, ürün kodu ön eki belirlenebilir,
kategoriler sistemdeki menü kategorilerine otomatik eşlenir.

### Adres kısıtı

Tarayıcı sunucunun **içinde** çalışır. Bu yüzden hedef adres, tarayıcıya verilmeden önce
`Altyapi/DisAdresDogrulayici.cs` içinde denetlenir; hedef adres ve varsa bütün gezinme
adımları için geçerlidir. Denetim yalnızca genel internet adreslerine izin verir ve
şunları reddeder:

| Reddedilen | Neden |
|---|---|
| `http`/`https` dışındaki şemalar (`file:`, `ftp:`, `data:`) | `file:///etc/passwd` sunucudaki dosyaları okuturdu |
| `127.0.0.1`, `localhost`, `::1` | uygulamanın kendisi |
| `10/8`, `172.16/12`, `192.168/16`, `100.64/10` | compose ağındaki veritabanı gibi iç servisler |
| `169.254.0.0/16` | bulut sağlayıcılarının kimlik bilgisi ucu |
| `fc00::/7`, IPv6 bağlantı-yerel, `::ffff:10.0.0.1` gibi gömülü IPv4 | aynı iç ağın IPv6 karşılıkları |
| İçinde kimlik bilgisi olan adresler (`http://ad:sifre@...`) | şifre kayıtlara ve ekran görüntülerine yazılırdı |

Alan adları çözümlenip **bütün** IP karşılıkları denetlenir; bir adres bile iç ağa
işaret ediyorsa istek reddedilir. Uç zaten yalnızca Admin rolüne açıktır, bu denetim
onun üzerine gelen ikinci katmandır.

Bilinen sınır: ad çözümlemesi denetim anında yapılır, dolayısıyla bir alan adı
denetimden hemen sonra iç bir adrese döndürülürse (DNS yeniden bağlama) bu kontrol
yakalamaz. Tam koruma için isteklerin ağ seviyesinde de sınırlanması gerekir.

### Kullanım notu

Bu modül, **erişimine izin verilen kaynaklardan** menü verisi içe aktarmak üzere
geliştirilmiştir. Hedef adres yapılandırma dosyasından okunur ve depoda tanımlı değildir.
Bir kaynağın verisini kullanmadan önce ilgili sitenin kullanım şartlarının ve
`robots.txt` dosyasının buna izin verdiğinden emin olunmalıdır.

---

## İş Kuralları

### Rezervasyon
- Varsayılan rezervasyon süresi **2 saattir**
- Çakışma tespiti: iki aralık, her biri diğerinin bitişinden önce başlıyorsa çakışır
- Kişi sayısına uyan **en küçük kapasiteli** masa seçilir (8 kişilik masa 2 kişiye verilmez)
- İptal edilen rezervasyonun masası anında yeniden kullanılabilir hale gelir
- Tamamlanmış veya iptal edilmiş rezervasyonlarda değişiklik yapılamaz
- Geçmiş tarihe rezervasyon oluşturulamaz veya güncellenemez
- Tarih, saat veya kişi sayısı değiştiğinde masa uygunluğu yeniden kontrol edilir

### Adisyon
- Bir masada aynı anda yalnızca bir açık adisyon olabilir
- Kişi sayısı, bağlı masaların toplam kapasitesini aşamaz — aşıyorsa masa eklenmesi gerekir
- Ana masa adisyondan çıkarılamaz
- Pasif masaya adisyon açılamaz, pasif masa birleştirilemez
- Ödeme tutarı kalan borçtan fazla olamaz
- Ödeme tamamlanmadan hesap kapatılamaz
- Kapanmış adisyona kalem eklenemez, ödeme alınamaz

### Stok
- Çıkış ve zayi işlemlerinde stok negatife düşemez
- Sayım işlemi miktarı doğrudan belirlenen değere eşitler (ekleme/çıkarma yapmaz)
- Adet, paket ve kutu birimlerinde ondalık miktar girilemez
- Pasif ürün üzerinde hareket yapılamaz
- Sipariş girildiğinde reçetedeki malzemeler düşer; malzemelerden biri yetersizse
  işlemin tamamı iptal edilir
- Sipariş kalemi iptal edilirse malzemeler stoğa geri yüklenir

### Personel ve Bordro
- Yönetim raporundaki personel ihtiyacı: her 20 müşteriye 1 garson, her 2 garsona 1 komi,
  vardiya başına en az 1 karşılama ve 1 kasa personeli
- Haftalık program kadro hesabı: her 10 müşteriye 1 garson, her 2 garsona 1 komi,
  her 15 müşteriye 1 mutfak personeli; vardiya başına en az 2 garson, 1 komi,
  1 mutfak, 1 karşılama, 1 kasa. Vardiyada 50'den fazla müşteri bekleniyorsa
  karşılama ve kasa personeli 2'ye çıkar
- Geçmiş haftaların ve geçmiş günlerin programı düzenlenemez
- İki ücret tipi vardır: **günlük** ve **aylık**. Hak edişleri farklı kaynaklardan
  hesaplandığı için bordro da bu ikisi için ayrı tutulur:
  - **Günlük:** çalışılan gün × yevmiye. Liste puantajdan üretilir; dönemde puantaj
    kaydı olmayan personel bordroda yer almaz
  - **Aylık:** dönem başına tam maaş (çalışılan gün sayısından bağımsız). Maaş devama
    bağlı olmadığı için liste puantajdan değil aktif personel kayıtlarından üretilir;
    dönemde hiç girişi olmayan personel de bordroda görünür. Puantaj yalnızca
    devamsızlık takibi içindir; 15 günün altında devam varsa uyarı verilir
- Her grup her dönem için bir kez aktarılmalıdır. Aktarım günlük ve aylık için ayrı
  gider kaydı oluşturur; tekrar aktarım denemesinde önceki aktarımın bilgisi
  gösterilerek onay istenir

---

## Bilinen Eksikler ve Geliştirme Alanları

- **Personel ihtiyacı iki farklı kural setiyle hesaplanır.** Bu bir tutarsızlık değil,
  ölçek farkıdır: yönetim raporu seçilen tarih aralığının *toplam* müşterisi üzerinden
  kaba bir tahmin verir (20 müşteri/garson), haftalık program ise *tek bir vardiyanın*
  kadrosunu kurar (10 müşteri/garson, ayrıca vardiya başına asgari kadro ve 50 müşteri
  üstünde artan karşılama/kasa). İki sayıyı eşitlemek yanlış olur. Yine de program
  tarafındaki katsayılar hâlâ frontend'e gömülüdür; ileride backend'den okunmaları
  gerekir.
- **Maliyet güncel fiyatla hesaplanıyor.** Satılan ürünün malzeme maliyeti, geçmişteki
  değil bugünkü malzeme fiyatlarıyla hesaplanır. Tam doğruluk için satış anındaki
  porsiyon maliyetinin adisyon kalemine yazılması gerekir.
- **Vardiya sınırı sabit.** Sabah/akşam ayrımı 16:00 üzerinden yapılır; 15:30'da başlayan
  ve akşam vardiyasına taşan bir rezervasyon sabah vardiyasına sayılır.
- **Memnuniyet ve yorum modülü yok.** Rezervasyon sonrası puanlama planlanmış ancak
  henüz geliştirilmemiştir.
- **Bildirim altyapısı yok.** SMS/e-posta ile rezervasyon onayı ve hatırlatma
  gönderilmiyor.
- **Tek şubelidir.** Çok şubeli yapı için tüm tabloların şube kimliğiyle
  ilişkilendirilmesi gerekir.

---

## Geliştirme Süreci

Proje aşamalı olarak geliştirilmiştir:

| Aşama | Kapsam |
|---|---|
| 1–7 | Terminal uygulaması: modeller, masa ve rezervasyon yönetimi, çakışma kontrolü, otomatik masa atama, personel yönetimi ve ihtiyaç hesabı |
| 8 | Katmanlı mimariye geçiş: model, servis, depo, arayüz ve yardımcı sınıfların ayrılması |
| 9 | Verilerin JSON dosyalarında kalıcı hale getirilmesi |
| 10 | Backend API'ye geçiş; iş kuralları yeniden yazılmadan mevcut servislerin API tarafından kullanılması |
| 11–14 | Frontend: rezervasyon, masa, personel ekranları ve yönetim paneli |
| 15–17 | MS SQL Server'a geçiş, ilişkisel tasarım, veritabanı seviyesi kontroller ve eşzamanlılık |
| 18 | Test ve dokümantasyon |
| Sonrası | Kimlik doğrulama ve yetkilendirme, denetim izi, haftalık program, stok, menü ve reçete, adisyon ve ödeme, gider ve kâr/zarar, puantaj ve bordro, menü içe aktarım |

Her aşamada önceki katmanların bozulmaması hedeflenmiştir. Örneğin JSON dosyalarından
MS SQL Server'a geçişte yalnızca depo sınıfları değiştirilmiş; servis, controller ve
frontend katmanlarına dokunulmamıştır.