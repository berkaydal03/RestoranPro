# İşletme Kılavuzu

Sistem bir müşteriye kurulduktan sonra günlük kontrol, sorun giderme ve
yedekten dönme işlemleri. Teknik bilgi gerektirmez; komutlar olduğu gibi
kopyalanır.

---

## 0. Komutları nereye yazacaksın

Bu kılavuzdaki bütün komutlar **sistemin kurulu olduğu bilgisayarda**, bir
komut penceresinde çalışır.

### Windows'ta

1. Başlat menüsüne **`Git Bash`** yaz, aç.
   *(Git Bash yoksa git-scm.com/download/win adresinden kurulur.)*
2. Açılan siyah pencereye projenin klasörüne git:

```bash
cd /c/Kurulum/RestoranPro
```

> Klasör yolu her kurulumda farklı olur. Windows Gezgini'nde klasörü açıp
> adres çubuğundaki yolu kopyalayabilirsin; `C:\Klasor\Alt` yerine
> `/c/Klasor/Alt` biçiminde yazılır (ters bölü değil düz bölü).

**Daha kolay yolu:** Windows Gezgini'nde proje klasörünü aç, boş bir yere sağ
tıkla, **"Open Git Bash here"** seçeneğine bas. Pencere zaten doğru klasörde
açılır, `cd` yazmana gerek kalmaz.

### Komut satırından nerede olduğunu anlama

Git Bash penceresinde, yazdığın yerin solundaki metin bulunduğun klasörü söyler:

```
kullanici@PC MINGW64 ~                              ← ev klasörü, komutlar ÇALIŞMAZ
kullanici@PC MINGW64 /c/.../RestoranPro (URUN)      ← doğru yer
```

`~` işareti "ev klasörü" demektir. Orada `docker compose` komutları çalışmaz,
çünkü sistemin ayar dosyası proje klasöründedir.

### Linux sunucuda

Terminal aç ve projenin klasörüne gir:

```bash
cd /opt/restoranpro
```

### Doğru yerde misin?

Şunu yaz:

```bash
docker compose ps
```

Servislerin listesi geliyorsa doğru yerdesin. `no configuration file` gibi bir
hata alıyorsan yanlış klasördesin.

---

## 1. Günlük kontrol

Sabah bir kere bakman yeterli:

```bash
docker compose ps
```

Beklenen çıktı — `uygulama` ve `veritabani` satırlarının **`healthy`** olması:

```
SERVICE       STATUS
uygulama      Up 5 minutes (healthy)
vekil         Up 5 minutes
veritabani    Up 9 minutes (healthy)
yedekleyici   Up 9 minutes
```

| Ne görürsen | Anlamı |
|---|---|
| `healthy` | Yolunda |
| `unhealthy` | Ayakta ama iş göremiyor → Bölüm 2 |
| `exited` / `restarting` | Çökmüş → Bölüm 2 |
| Servis listede yok | Hiç başlatılmamış → `docker compose up -d` |

> **`veritabani-kurulum` listede yoksa sorun yok.** O servis açılışta bir kez
> çalışır, işini bitirir ve kapanır; bu yüzden normal listede görünmez. Görürsen
> ve yanında `Exited (0)` yazıyorsa yine sorunsuz demektir — sıfır, "başarıyla
> bitti" anlamına gelir. `Exited (1)` görürsen kayıtlarına bakılmalıdır:
>
> ```bash
> docker compose logs veritabani-kurulum
> ```

---

## 2. "Sistem hata veriyor" dediler

Sırayla uygula. Çoğu sorun 3. adımda biter.

### Adım 1 — Ayakta mı?

```bash
docker compose ps
```

### Adım 2 — Veritabanına ulaşabiliyor mu?

```bash
curl -k https://localhost/saglik
```

- **`Healthy`** → Program sağlam. Sorun büyük ihtimalle kullanıcıda, tarayıcıda
  ya da ağda. Kullanıcıya "sayfayı yenile" ve "çıkış yapıp tekrar gir" dedir.
- **`Unhealthy`** → Veritabanı düşmüş. Adım 3'e geç.

### Adım 3 — Yeniden başlat

```bash
docker compose restart
```

Yaklaşık yarım dakika sürer. **Veri kaybolmaz.** Sonra Adım 1'i tekrarla.

### Adım 4 — Hâlâ düzelmediyse: kayıtları oku

```bash
docker compose logs --tail 200 uygulama | grep ERR
```

Çıkan satırlar "ne zaman, hangi işlemde hata oldu"yu söyler. Anlamadığın bir
şey görürsen o satırları olduğu gibi kopyala.

Canlı izlemek için (sorunu tekrar ettirirken faydalı):

```bash
docker compose logs -f uygulama
```

Çıkmak için **Ctrl+C**.

---

## 3. "Veri silindi" / "Yanlışlıkla sildik"

> **Önce dur ve oku.** Geri yükleme, sistemi **yedeğin alındığı ana** döndürür.
> O andan sonra girilen her şey (adisyonlar, rezervasyonlar, stok hareketleri)
> silinir. Yedek gece 4'te alındıysa, o günün tüm işlemleri gider.
>
> Yani: kaybedilen veri, yedekten dönerek kaybedilecek veriden büyük mü?
> Emin değilsen önce bölüm 4'teki "yedekleri listele" ile hangi yedeklerin
> olduğuna bak.

### Adım 1 — Hangi yedekler var?

```bash
bash betikler/yedek-geri-yukle.sh
```

Dosya adı vermeden çalıştırınca sadece listeler, hiçbir şeye dokunmaz:

```
-rw-r----- 1 mssql mssql 5.9M Aug 24 20:38 /yedekler/RestoranDB-20260824-203826.bak
-rw-r----- 1 mssql mssql 5.9M Aug 24 23:25 /yedekler/RestoranDB-20260824-232506.bak
```

Dosya adındaki sayı tarih ve saattir: `20260824-203826` → 24.08.2026, 20:38:26.

### Adım 2 — Geri yükle

Dönmek istediğin yedeğin adını ver:

```bash
bash betikler/yedek-geri-yukle.sh RestoranDB-20260824-203826.bak
```

`evet` yazmanı isteyecek. Betik sırayla:
uygulamayı durdurur → geri yükler → uygulamayı başlatır → sağlığını kontrol eder.

### Adım 3 — Doğrula

Sisteme gir ve kayıtların döndüğünü gözle kontrol et.

---

## 4. Yedekler

### Otomatik

Her gece **04:00**'te otomatik yedek alınır ve okunabilirliği doğrulanır.
Son **14** yedek saklanır, eskiler silinir.

Çalışıyor mu diye bakmak için:

```bash
docker compose logs yedekleyici | tail -5
```

Son satır sıradaki yedeğin saatini söyler. Bunu ayda bir kontrol et.

### Elle yedek

Riskli bir işlemden önce (toplu fiyat güncellemesi, dönem kapanışı) elle yedek al:

```bash
bash betikler/yedek-al.sh
```

### Dış kopya (makine dışına)

Her yedek, alındıktan sonra **ikinci bir yere** de kopyalanır. Nereye
kopyalanacağı `.env` dosyasındaki `YEDEK_HEDEF` ile belirlenir:

```
YEDEK_HEDEF=D:/RestoranYedek                         (harici disk)
YEDEK_HEDEF=/c/Users/KULLANICI/Google Drive/Yedek    (bulut istemcisi klasörü)
YEDEK_HEDEF=/mnt/nas/restoran                        (ağ sürücüsü, Linux)
```

> **En pratik yöntem:** Makineye Google Drive ya da Dropbox masaüstü
> uygulamasını kur, `YEDEK_HEDEF` değerini o programın senkronize ettiği
> klasöre ayarla. Yedekler her gece kendiliğinden buluta çıkar; ayrıca bir
> şifre veya anahtar ayarlaman gerekmez.

**Bu ayar önemlidir.** Varsayılan değer (`./yedek-kopya`) aynı makinededir ve
disk bozulduğunda / makine kaybolduğunda hiçbir işe yaramaz.

Çalıştığını şuradan görürsün:

```bash
docker compose logs yedekleyici | grep "Dış kopya"
```

Beklenen: `Dış kopya alındı: /yedek-kopya/RestoranDB-....bak (6.1M)`

Eğer `UYARI: Dış kopya ...` görüyorsan hedef klasör bağlı değil demektir —
yedekler yalnızca bu makinede duruyor.

### Makine tamamen kaybolduysa

Yeni makineye sistemi kur, buluttaki/harici diskteki `.bak` dosyasını
`YEDEK_HEDEF` klasörüne koy ve geri yükle:

```bash
bash betikler/yedek-geri-yukle.sh RestoranDB-20260824-205739.bak
```

Betik dosyayı hem yerel yedeklerde hem dış kopyada arar; yerel klasör boş olsa
bile dış kopyadan geri yükler. Bu senaryo test edildi.

---

## 4b. HTTPS ve adres

Sisteme **https://** ile girilir. `http://` yazılırsa otomatik olarak https'e
yönlendirilir.

Adres `.env` dosyasındaki `SITE_ADRES` ile belirlenir ve iki farklı davranış
üretir:

### Gerçek alan adı varsa

```
SITE_ADRES=kafeadi.com
```

Sertifika otomatik alınır ve otomatik yenilenir; tarayıcı hiçbir uyarı vermez.
Şartlar: alan adının bu makineye yönlendirilmiş olması, ve 80 ile 443
portlarının internete açık olması.

### Yerel ağ kurulumu (alan adı yok)

```
SITE_ADRES=localhost
```

Sistem kendi sertifikasını üretir. Bağlantı yine şifrelidir, ancak sertifikayı
tanıyan bir kurum olmadığı için **tarayıcı "güvenli değil" uyarısı verir.**

Bu uyarı normaldir; "Gelişmiş → Yine de devam et" ile geçilir. Kalıcı olarak
kaldırmak için sistemin ürettiği kök sertifikanın kullanılan cihazlara
(tabletler, kasa bilgisayarı) kurulması gerekir:

```bash
docker compose cp vekil:/data/caddy/pki/authorities/local/root.crt ./kok-sertifika.crt
```

Çıkan dosya her cihaza "güvenilen kök sertifika" olarak eklenir. Bunu kurulum
sırasında bir kez yapman yeterli.

### Sertifika sorunları

```bash
docker compose logs vekil | tail -20
```

Gerçek alan adı kullanıyorsan ve sertifika alınamıyorsa, en sık sebepler:
alan adı bu makineye yönlenmiyor, ya da 80/443 portları kapalı.

---

## 5. Yılda bir: yedek tatbikatı

Yedeğin gerçekten işe yaradığını, ihtiyacın olduğu gün değil **önceden**
öğrenmelisin.

Yılda bir kez, sistemin boş olduğu bir saatte:

1. Elle yedek al
2. Test için bir rezervasyon oluştur
3. Bir önceki yedekten geri dön
4. Oluşturduğun test rezervasyonunun **kaybolduğunu** gör

Kayboldu ise geri yükleme gerçekten çalışıyor demektir.

**Denenmemiş yedek, yedek sayılmaz.**

---

## 6. Sık kullanılanlar

> Bütün komutlar **proje klasöründe** çalıştırılır (bkz. Bölüm 0). Yanlış
> klasördeysen `no configuration file provided` hatası alırsın.

| Ne yapmak istiyorsun | Komut |
|---|---|
| Durum kontrolü | `docker compose ps` |
| Sağlık kontrolü | `curl -k https://localhost/saglik` |
| Yeniden başlat | `docker compose restart` |
| Sistemi durdur | `docker compose down` |
| Sistemi başlat | `docker compose up -d` |
| Son hatalar | `docker compose logs --tail 200 uygulama \| grep ERR` |
| Canlı izle | `docker compose logs -f uygulama` |
| Elle yedek | `bash betikler/yedek-al.sh` |
| Yedekleri listele | `bash betikler/yedek-geri-yukle.sh` |
| Güncelleme sonrası | `docker compose up -d --build` |

`docker compose down` **veriyi silmez**, sadece durdurur.

> Tek istisna: `docker compose down -v`. Buradaki `-v` **bütün veriyi ve
> yedekleri kalıcı olarak siler.** Bu komutu müşteri kurulumunda asla kullanma.

---

## 6b. Sık karşılaşılan hatalar

### `no configuration file provided: not found`

**Sebep:** Yanlış klasördesin. En sık yapılan hata bu.

**Çözüm:** Önce proje klasörüne gir, sonra komutu tekrarla:

```bash
cd /c/Kurulum/RestoranPro
```

Bölüm 0'daki "Open Git Bash here" yöntemiyle bu hatayı hiç almazsın.

---

### `port is already allocated` / `address already in use`

**Sebep:** 80, 443 ya da 1433 portunu başka bir program tutuyor. Genelde IIS,
Skype ya da başka bir web sunucusu.

**Çözüm:** Portu tutan programı kapat, ya da sistemi zaten çalışıyorken tekrar
başlatmaya çalışmadığından emin ol:

```bash
docker compose ps
```

---

### Tarayıcı "güvenli değil" diyor

**Sebep:** Alan adı olmayan kurulumlarda normaldir; bağlantı yine şifrelidir.

**Çözüm:** Bölüm 4b'deki kök sertifika kurulumu.

---

### `Cannot connect to the Docker daemon`

**Sebep:** Docker Desktop çalışmıyor.

**Çözüm:** Docker Desktop'ı başlat, simgesi yeşile dönene kadar bekle, sonra
komutu tekrarla.

---

## 7. Bilinen sınırlar

Bunlar henüz çözülmedi; müşteriye söz verirken dikkate al.

**Uzaktan bakılamıyor.** Bu komutların hepsi sistemin kurulu olduğu
bilgisayarda çalışır. Uzaktan kontrol için uzak masaüstü (AnyDesk, TeamViewer)
kurulmalı ya da sistem bir sunucuda barındırılmalı.

**Otomatik uyarı yok.** Sistem gece çökerse kimse haber vermez; ertesi gün
müşteri arayınca öğrenilir.

**Yerel kurulumda sertifika uyarısı.** Alan adı olmayan kurulumlarda tarayıcı
"güvenli değil" der. Bölüm 4b'deki kök sertifika kurulumu bunu çözer.
