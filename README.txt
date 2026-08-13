# Restoran Rezervasyon Sistemi

Restoran masalarının, rezervasyonlarının ve personelinin yönetildiği bir web uygulaması.
Rezervasyon oluşturulurken uygun masa otomatik olarak seçilir, saat çakışmaları engellenir
ve girilen tarih aralığı için personel ihtiyacı hesaplanır.

## Kullanılan Teknolojiler

- C# / .NET 9
- ASP.NET Core Web API
- ADO.NET (Microsoft.Data.SqlClient)
- MS SQL Server Express
- HTML, CSS, JavaScript (fetch API)
- Swagger (API dokümantasyonu ve testi)

## Proje Klasör Yapısı

RestoranAPI/
├── Controllers/ API uç noktaları
│ ├── MasaController.cs
│ ├── RezervasyonController.cs
│ ├── PersonelController.cs
│ └── RaporController.cs
├── Servisler/ İş kuralları
│ ├── RezervasyonServisi.cs
│ ├── MasaAtamaBotu.cs
│ └── PersonelHesaplamaBotu.cs
├── Depolar/ Veritabanı erişimi
│ ├── MasaDeposu.cs
│ ├── RezervasyonDeposu.cs
│ └── PersonelDeposu.cs
├── Models/ Veri modelleri ve istek nesneleri
├── wwwroot/ Frontend sayfaları
│ ├── index.html
│ ├── masalar.html
│ ├── rezervasyonlar.html
│ ├── yeni-rezervasyon.html
│ ├── detay.html
│ ├── personeller.html
│ ├── yonetim.html
│ └── stil.css
├── appsettings.json Bağlantı ayarları
└── Program.cs Uygulama başlangıcı

## Veritabanının Hazırlanması

1. SQL Server Express ve SQL Server Management Studio kurulu olmalıdır.
2. SSMS'te yeni sorgu açıp veritabanını oluşturun:

```sql
CREATE DATABASE RestoranDB;
```

3. `veritabani.sql` dosyasındaki tablo oluşturma komutlarını çalıştırın.
4. `appsettings.json` içindeki bağlantı bilgisini kendi sunucu adınıza göre güncelleyin:

```json
"ConnectionStrings": {
  "RestoranDB": "Server=.\\SQLEXPRESS;Database=RestoranDB;Trusted_Connection=True;TrustServerCertificate=True;"
}
```

## Backend Uygulamasının Çalıştırılması

1. Projeyi Visual Studio ile açın.
2. F5 tuşuna basın veya "https" profiliyle başlatın.
3. Uygulama varsayılan olarak `https://localhost:7235` adresinde çalışır.
4. API uç noktalarını test etmek için `https://localhost:7235/swagger` adresini kullanın.

## Frontend Uygulamasının Çalıştırılması

Frontend sayfaları backend ile aynı projede, `wwwroot` klasöründe bulunur.
Ayrı bir sunucu çalıştırmaya gerek yoktur.

Uygulama başlatıldıktan sonra tarayıcıdan `https://localhost:7235` adresine girildiğinde
ana sayfa açılır.

## Temel Özelliklerin Kullanımı

### Masa Yönetimi
`Masalar` sayfasından masalar listelenir, yeni masa eklenir ve mevcut masalar güncellenir.
Gelecek tarihli rezervasyonu bulunan bir masa pasife alınamaz.

### Rezervasyon Oluşturma
`Yeni Rezervasyon` sayfasında müşteri bilgileri, tarih, saat ve kişi sayısı girilir.
Bilgiler girildikçe uygun masalar anlık olarak listelenir.
Sistem, kişi sayısına uyan en küçük kapasiteli masayı otomatik atar.
Uygun masa bulunamazsa rezervasyon oluşturulmaz.

### Rezervasyon Yönetimi
`Rezervasyonlar` sayfasında kayıtlar listelenir, tarihe ve duruma göre filtrelenir.
Detay sayfasından tarih, saat ve kişi sayısı güncellenebilir; durum değiştirilebilir;
rezervasyon iptal edilebilir. Güncelleme sırasında masa uygunluğu yeniden kontrol edilir.

### Personel Yönetimi
`Personeller` sayfasından personel listelenir, eklenir ve bilgileri güncellenir.
Çalışma durumu aktif/pasif olarak değiştirilebilir.

### Yönetim Ekranı
`Yönetim` sayfasında seçilen tarih için toplam rezervasyon, toplam müşteri,
iptal edilen rezervasyon ve aktif masa sayıları görüntülenir.
Personel ihtiyacı aşağıdaki kurallara göre hesaplanır:

- Her 20 müşteri için 1 garson
- Her 2 garson için 1 komi
- Her vardiyada en az 1 karşılama personeli
- Her vardiyada en az 1 kasa personeli

Rezervasyonların saatlere göre dağılımı grafik olarak gösterilir.