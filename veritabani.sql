/* ============================================================================
   RESTORAN YÖNETİM SİSTEMİ — VERİTABANI KURULUM BETİĞİ
   ----------------------------------------------------------------------------
   Bu betik sıfırdan kurulum yapar. Sırayla şunları oluşturur:
     1. Veritabanı
     2. Tablolar (bağımlılık sırasına göre)
     3. İndeksler
     4. Tetikleyici (rezervasyon çakışma kontrolü)
     5. Saklı yordam (rezervasyon arşivleme)
     6. Başlangıç verisi (opsiyonel — en altta, yorum içinde)

   Kullanım: SSMS'te yeni sorgu penceresi açıp bu dosyanın tamamını çalıştırın.
   ============================================================================ */


/* ============================================================================
   1. VERİTABANI
   ============================================================================ */

IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = 'RestoranDB')
BEGIN
    CREATE DATABASE RestoranDB;
END
GO

USE RestoranDB;
GO


/* ============================================================================
   2. TABLOLAR
   ============================================================================ */

/* ---------------------------------------------------------------------------
   2.1  Kullanıcılar — oturum ve yetkilendirme
        Rol: 0 Admin, 1 Kasiyer, 2 Muhasebe, 3 IK
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Kullanicilar', 'U') IS NULL
BEGIN
    CREATE TABLE Kullanicilar
    (
        KullaniciId   INT IDENTITY(1,1) PRIMARY KEY,
        KullaniciAdi  NVARCHAR(50)  NOT NULL UNIQUE,
        SifreHash     NVARCHAR(200) NOT NULL,
        AdSoyad       NVARCHAR(100) NOT NULL,
        Rol           INT           NOT NULL,
        Aktiflik      BIT           NOT NULL DEFAULT 1
    );
END
GO

/* ---------------------------------------------------------------------------
   2.2  Denetim izi
   --------------------------------------------------------------------------- */
IF OBJECT_ID('AuditLog', 'U') IS NULL
BEGIN
    CREATE TABLE AuditLog
    (
        LogId         INT IDENTITY(1,1) PRIMARY KEY,
        Tarih         DATETIME      NOT NULL DEFAULT GETDATE(),
        KullaniciAdi  NVARCHAR(50)  NULL,
        Rol           NVARCHAR(20)  NULL,
        Islem         NVARCHAR(30)  NOT NULL,
        Varlik        NVARCHAR(30)  NOT NULL,
        KayitNo       NVARCHAR(30)  NULL,
        Detay         NVARCHAR(500) NULL
    );
END
GO

/* ---------------------------------------------------------------------------
   2.3  Masalar
        Bolum: 0 Salon, 1 Teras, 2 OzelAlan
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Masalar', 'U') IS NULL
BEGIN
    CREATE TABLE Masalar
    (
        MasaId    INT IDENTITY(1,1) PRIMARY KEY,
        MasaNo    NVARCHAR(20) NOT NULL UNIQUE,
        Kapasite  INT          NOT NULL,
        Bolum     INT          NOT NULL,
        Aktiflik  BIT          NOT NULL
    );
END
GO

/* ---------------------------------------------------------------------------
   2.4  Müşteriler — telefona göre tekilleştirilir
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Musteriler', 'U') IS NULL
BEGIN
    CREATE TABLE Musteriler
    (
        MusteriId  INT IDENTITY(1,1) PRIMARY KEY,
        AdSoyad    NVARCHAR(100) NOT NULL,
        TelNo      NVARCHAR(20)  NOT NULL
    );
END
GO

/* ---------------------------------------------------------------------------
   2.5  Personeller
        Gorev:      0 Garson, 1 Komi, 2 KarsilamaPersoneli,
                    3 MutfakPersoneli, 4 KasaPersoneli
        UcretTipi:  1 Gunluk, 2 Aylik
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Personeller', 'U') IS NULL
BEGIN
    CREATE TABLE Personeller
    (
        PersonelId      INT IDENTITY(1,1) PRIMARY KEY,
        PersonelNo      NVARCHAR(20)  NOT NULL UNIQUE,
        AdSoyad         NVARCHAR(100) NOT NULL,
        Gorev           INT           NOT NULL,
        CalismaDurumu   BIT           NOT NULL,
        UcretTipi       INT           NOT NULL DEFAULT 1,
        UcretTutari     DECIMAL(10,2) NOT NULL DEFAULT 0,

        CONSTRAINT CK_Personel_UcretTipi CHECK (UcretTipi IN (1, 2))
    );
END
GO

/* ---------------------------------------------------------------------------
   2.6  Rezervasyonlar
        RezDurum: 0 Beklemede, 1 Onaylandi, 2 MusteriGeldi,
                  3 Tamamlandi, 4 IptalEdildi, 5 MusteriGelmedi
        Kaynak:   0 Telefon, 1 Web, 2 YuruyerekGelen,
                  3 Uygulama, 4 SosyalMedya, 5 Diger
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Rezervasyonlar', 'U') IS NULL
BEGIN
    CREATE TABLE Rezervasyonlar
    (
        RezervasyonId  INT IDENTITY(1,1) PRIMARY KEY,
        RezNo          NVARCHAR(20)  NOT NULL UNIQUE,
        MusteriId      INT           NOT NULL,
        MasaId         INT           NULL,
        RezZaman       DATETIME      NOT NULL,
        KisiSayisi     INT           NOT NULL,
        RezSure        NVARCHAR(20)  NULL,
        RezDurum       INT           NOT NULL,
        OzelNot        NVARCHAR(500) NULL,
        Kaynak         INT           NOT NULL DEFAULT 0,

        FOREIGN KEY (MusteriId) REFERENCES Musteriler(MusteriId),
        FOREIGN KEY (MasaId)    REFERENCES Masalar(MasaId)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.7  Rezervasyon arşivi — IDENTITY yok, özgün kimlik korunur
   --------------------------------------------------------------------------- */
IF OBJECT_ID('RezervasyonlarArsiv', 'U') IS NULL
BEGIN
    CREATE TABLE RezervasyonlarArsiv
    (
        RezervasyonId  INT           PRIMARY KEY,
        RezNo          NVARCHAR(20)  NOT NULL,
        MusteriId      INT           NOT NULL,
        MasaId         INT           NULL,
        RezZaman       DATETIME      NOT NULL,
        KisiSayisi     INT           NOT NULL,
        RezSure        NVARCHAR(20)  NULL,
        RezDurum       INT           NOT NULL,
        OzelNot        NVARCHAR(500) NULL,
        ArsivTarihi    DATETIME      NOT NULL DEFAULT GETDATE()
    );
END
GO

/* ---------------------------------------------------------------------------
   2.8  Haftalık çalışma programı
        HaftaBaslangic her zaman ilgili haftanın pazartesisidir.
   --------------------------------------------------------------------------- */
IF OBJECT_ID('HaftalikProgram', 'U') IS NULL
BEGIN
    CREATE TABLE HaftalikProgram
    (
        ProgramId       INT IDENTITY(1,1) PRIMARY KEY,
        HaftaBaslangic  DATE         NOT NULL,
        PersonelNo      NVARCHAR(20) NOT NULL,
        Pazartesi       NVARCHAR(30) NULL,
        Sali            NVARCHAR(30) NULL,
        Carsamba        NVARCHAR(30) NULL,
        Persembe        NVARCHAR(30) NULL,
        Cuma            NVARCHAR(30) NULL,
        Cumartesi       NVARCHAR(30) NULL,
        Pazar           NVARCHAR(30) NULL,

        CONSTRAINT UQ_Program UNIQUE (HaftaBaslangic, PersonelNo)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.9  Puantaj — günlük giriş/çıkış
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Puantaj', 'U') IS NULL
BEGIN
    CREATE TABLE Puantaj
    (
        PuantajId          INT IDENTITY(1,1) PRIMARY KEY,
        PersonelNo         NVARCHAR(20)  NOT NULL,
        Tarih              DATE          NOT NULL,
        GirisZamani        DATETIME      NULL,
        CikisZamani        DATETIME      NULL,
        PlanlananVardiya   NVARCHAR(30)  NULL,
        Aciklama           NVARCHAR(200) NULL,
        KaydedenKullanici  NVARCHAR(50)  NULL,

        CONSTRAINT UQ_Puantaj UNIQUE (PersonelNo, Tarih)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.10  Tedarikçiler
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Tedarikciler', 'U') IS NULL
BEGIN
    CREATE TABLE Tedarikciler
    (
        TedarikciId  INT IDENTITY(1,1) PRIMARY KEY,
        Ad           NVARCHAR(100) NOT NULL,
        Telefon      NVARCHAR(20)  NULL,
        Aktiflik     BIT           NOT NULL DEFAULT 1
    );
END
GO

/* ---------------------------------------------------------------------------
   2.11  Stok ürünleri
         Kategori: 0 Gida, 1 Icecek, 2 Temizlik, 3 Sarf, 4 Diger
         Birim:    0 Kilogram, 1 Litre, 2 Adet, 3 Paket, 4 Kutu
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Urunler', 'U') IS NULL
BEGIN
    CREATE TABLE Urunler
    (
        UrunId         INT IDENTITY(1,1) PRIMARY KEY,
        UrunKodu       NVARCHAR(20)  NOT NULL UNIQUE,
        UrunAdi        NVARCHAR(100) NOT NULL,
        Kategori       INT           NOT NULL,
        Birim          INT           NOT NULL,
        MevcutMiktar   DECIMAL(10,2) NOT NULL DEFAULT 0,
        KritikSeviye   DECIMAL(10,2) NOT NULL DEFAULT 0,
        BirimFiyat     DECIMAL(10,2) NULL,
        TedarikciId    INT           NULL,
        Aktiflik       BIT           NOT NULL DEFAULT 1,

        FOREIGN KEY (TedarikciId) REFERENCES Tedarikciler(TedarikciId)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.12  Stok hareketleri
         HareketTipi: 0 Giris, 1 Cikis, 2 Sayim, 3 Zayi
         Önceki ve sonraki miktar saklanır — denetlenebilir geçmiş için.
   --------------------------------------------------------------------------- */
IF OBJECT_ID('StokHareketleri', 'U') IS NULL
BEGIN
    CREATE TABLE StokHareketleri
    (
        HareketId      INT IDENTITY(1,1) PRIMARY KEY,
        UrunId         INT           NOT NULL,
        HareketTipi    INT           NOT NULL,
        Miktar         DECIMAL(10,2) NOT NULL,
        OncekiMiktar   DECIMAL(10,2) NOT NULL,
        SonrakiMiktar  DECIMAL(10,2) NOT NULL,
        Tarih          DATETIME      NOT NULL DEFAULT GETDATE(),
        KullaniciAdi   NVARCHAR(50)  NULL,
        Aciklama       NVARCHAR(300) NULL,

        FOREIGN KEY (UrunId) REFERENCES Urunler(UrunId)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.13  Menü ürünleri
         Kategori: 0 Baslangic, 1 AnaYemek, 2 Tatli,
                   3 SicakIcecek, 4 SogukIcecek, 5 Diger
   --------------------------------------------------------------------------- */
IF OBJECT_ID('MenuUrunleri', 'U') IS NULL
BEGIN
    CREATE TABLE MenuUrunleri
    (
        MenuUrunId       INT IDENTITY(1,1) PRIMARY KEY,
        MenuKodu         NVARCHAR(20)  NOT NULL UNIQUE,
        Ad               NVARCHAR(100) NOT NULL,
        Kategori         INT           NOT NULL,
        SatisFiyati      DECIMAL(10,2) NOT NULL,
        Aciklama         NVARCHAR(300) NULL,
        HazirlamaSuresi  INT           NULL,
        Aktiflik         BIT           NOT NULL DEFAULT 1
    );
END
GO

/* ---------------------------------------------------------------------------
   2.14  Reçeteler — menü ürünü ↔ stok ürünü ilişkisi
         Miktar, stok biriminin ondalığı cinsindendir (150 gr un = 0.15 kg).
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Receteler', 'U') IS NULL
BEGIN
    CREATE TABLE Receteler
    (
        ReceteId     INT IDENTITY(1,1) PRIMARY KEY,
        MenuUrunId   INT           NOT NULL,
        UrunId       INT           NOT NULL,
        Miktar       DECIMAL(10,4) NOT NULL,

        FOREIGN KEY (MenuUrunId) REFERENCES MenuUrunleri(MenuUrunId),
        FOREIGN KEY (UrunId)     REFERENCES Urunler(UrunId),
        CONSTRAINT UQ_Recete UNIQUE (MenuUrunId, UrunId)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.15  Adisyonlar
         Durum: 0 Acik, 1 Kapandi, 2 Iptal
         MasaId ana masayı gösterir; birleşik masalar AdisyonMasalari'nda.
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Adisyonlar', 'U') IS NULL
BEGIN
    CREATE TABLE Adisyonlar
    (
        AdisyonId       INT IDENTITY(1,1) PRIMARY KEY,
        AdisyonNo       NVARCHAR(20)  NOT NULL UNIQUE,
        MasaId          INT           NOT NULL,
        RezervasyonId   INT           NULL,
        KisiSayisi      INT           NOT NULL DEFAULT 1,
        AcilisZamani    DATETIME      NOT NULL DEFAULT GETDATE(),
        KapanisZamani   DATETIME      NULL,
        Durum           INT           NOT NULL DEFAULT 0,
        ToplamTutar     DECIMAL(10,2) NOT NULL DEFAULT 0,
        OdenenTutar     DECIMAL(10,2) NOT NULL DEFAULT 0,
        AcanKullanici   NVARCHAR(50)  NULL,
        Aciklama        NVARCHAR(300) NULL,

        FOREIGN KEY (MasaId)        REFERENCES Masalar(MasaId),
        FOREIGN KEY (RezervasyonId) REFERENCES Rezervasyonlar(RezervasyonId)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.16  Adisyon masaları — masa birleştirme
   --------------------------------------------------------------------------- */
IF OBJECT_ID('AdisyonMasalari', 'U') IS NULL
BEGIN
    CREATE TABLE AdisyonMasalari
    (
        AdisyonMasaId   INT IDENTITY(1,1) PRIMARY KEY,
        AdisyonId       INT      NOT NULL,
        MasaId          INT      NOT NULL,
        AnaMasaMi       BIT      NOT NULL DEFAULT 0,
        EklenmeZamani   DATETIME NOT NULL DEFAULT GETDATE(),

        FOREIGN KEY (AdisyonId) REFERENCES Adisyonlar(AdisyonId),
        FOREIGN KEY (MasaId)    REFERENCES Masalar(MasaId),
        CONSTRAINT UQ_AdisyonMasa UNIQUE (AdisyonId, MasaId)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.17  Adisyon kalemleri
         BirimFiyat satış anında dondurulur; menü fiyatı sonradan değişse bile
         geçmiş adisyonlar bozulmaz.
   --------------------------------------------------------------------------- */
IF OBJECT_ID('AdisyonKalemleri', 'U') IS NULL
BEGIN
    CREATE TABLE AdisyonKalemleri
    (
        KalemId           INT IDENTITY(1,1) PRIMARY KEY,
        AdisyonId         INT           NOT NULL,
        MenuUrunId        INT           NOT NULL,
        Adet              INT           NOT NULL,
        BirimFiyat        DECIMAL(10,2) NOT NULL,
        ToplamFiyat       DECIMAL(10,2) NOT NULL,
        EklenmeZamani     DATETIME      NOT NULL DEFAULT GETDATE(),
        EkleyenKullanici  NVARCHAR(50)  NULL,
        IptalEdildi       BIT           NOT NULL DEFAULT 0,
        Aciklama          NVARCHAR(200) NULL,

        FOREIGN KEY (AdisyonId)  REFERENCES Adisyonlar(AdisyonId),
        FOREIGN KEY (MenuUrunId) REFERENCES MenuUrunleri(MenuUrunId)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.18  Ödemeler
         OdemeTipi: 0 Nakit, 1 KrediKarti, 2 YemekKarti, 3 Diger
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Odemeler', 'U') IS NULL
BEGIN
    CREATE TABLE Odemeler
    (
        OdemeId         INT IDENTITY(1,1) PRIMARY KEY,
        AdisyonId       INT           NOT NULL,
        Tutar           DECIMAL(10,2) NOT NULL,
        OdemeTipi       INT           NOT NULL,
        Zaman           DATETIME      NOT NULL DEFAULT GETDATE(),
        AlanKullanici   NVARCHAR(50)  NULL,

        FOREIGN KEY (AdisyonId) REFERENCES Adisyonlar(AdisyonId)
    );
END
GO

/* ---------------------------------------------------------------------------
   2.19  Giderler
         Kategori: 0 Personel, 1 Kira, 2 Elektrik, 3 Su, 4 DogalGaz,
                   5 Internet, 6 Malzeme, 7 Bakim, 8 Vergi, 9 Diger
   --------------------------------------------------------------------------- */
IF OBJECT_ID('Giderler', 'U') IS NULL
BEGIN
    CREATE TABLE Giderler
    (
        GiderId            INT IDENTITY(1,1) PRIMARY KEY,
        Tarih              DATE          NOT NULL,
        Kategori           INT           NOT NULL,
        Tutar              DECIMAL(10,2) NOT NULL,
        Aciklama           NVARCHAR(300) NULL,
        TekrarEden         BIT           NOT NULL DEFAULT 0,
        KaydedenKullanici  NVARCHAR(50)  NULL,
        KayitZamani        DATETIME      NOT NULL DEFAULT GETDATE()
    );
END
GO

/* ---------------------------------------------------------------------------
   2.20  Bordro aktarımları — mükerrer aktarım kontrolü

         Günlük ve aylık ücretliler ayrı hesaplanıp ayrı gidere aktarılır.
         UcretTipi bu yüzden burada da tutulur: kontrol dönem + ücret tipi
         bazındadır, aynı dönemin günlük aktarımı aylığı engellemez.
   --------------------------------------------------------------------------- */
IF OBJECT_ID('BordroAktarimlari', 'U') IS NULL
BEGIN
    CREATE TABLE BordroAktarimlari
    (
        AktarimId         INT IDENTITY(1,1) PRIMARY KEY,
        Baslangic         DATE          NOT NULL,
        Bitis             DATE          NOT NULL,
        UcretTipi         INT           NOT NULL DEFAULT 1,
        GiderId           INT           NOT NULL,
        Tutar             DECIMAL(10,2) NOT NULL,
        PersonelSayisi    INT           NOT NULL,
        AktarimZamani     DATETIME      NOT NULL DEFAULT GETDATE(),
        AktaranKullanici  NVARCHAR(50)  NULL,
        IptalEdildi       BIT           NOT NULL DEFAULT 0,

        CONSTRAINT CK_Bordro_UcretTipi CHECK (UcretTipi IN (1, 2)),
        FOREIGN KEY (GiderId) REFERENCES Giderler(GiderId)
    );
END
GO


/* ============================================================================
   3. İNDEKSLER

   INCLUDE ile kapsayıcı indeks kullanılır: sorgu indeksten karşılanır,
   tabloya hiç gidilmez. Rezervasyon masa indeksi filtrelenmiştir; masası
   olmayan (iptal edilmiş) kayıtlar indekste yer kaplamaz.
   ============================================================================ */

/* --- Rezervasyon ---------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Rez_Masa_Zaman')
    CREATE INDEX IX_Rez_Masa_Zaman
        ON Rezervasyonlar (MasaId, RezZaman)
        INCLUDE (RezDurum)
        WHERE MasaId IS NOT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Rez_Zaman')
    CREATE INDEX IX_Rez_Zaman
        ON Rezervasyonlar (RezZaman)
        INCLUDE (RezDurum, KisiSayisi, MasaId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Rez_Durum')
    CREATE INDEX IX_Rez_Durum ON Rezervasyonlar (RezDurum, RezZaman);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Rez_Kaynak')
    CREATE INDEX IX_Rez_Kaynak ON Rezervasyonlar (Kaynak, RezZaman);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Arsiv_Zaman')
    CREATE INDEX IX_Arsiv_Zaman ON RezervasyonlarArsiv (RezZaman);
GO

/* --- Denetim izi ---------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Audit_Tarih')
    CREATE INDEX IX_Audit_Tarih ON AuditLog (Tarih DESC);
GO

/* --- Stok ---------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Urun_Kategori')
    CREATE INDEX IX_Urun_Kategori ON Urunler (Kategori, Aktiflik);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Hareket_Urun_Tarih')
    CREATE INDEX IX_Hareket_Urun_Tarih ON StokHareketleri (UrunId, Tarih DESC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Hareket_Tarih')
    CREATE INDEX IX_Hareket_Tarih ON StokHareketleri (Tarih DESC);
GO

/* --- Menü ---------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Menu_Kategori')
    CREATE INDEX IX_Menu_Kategori ON MenuUrunleri (Kategori, Aktiflik);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Recete_Menu')
    CREATE INDEX IX_Recete_Menu ON Receteler (MenuUrunId);
GO

/* --- Adisyon ------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Adisyon_Masa_Durum')
    CREATE INDEX IX_Adisyon_Masa_Durum ON Adisyonlar (MasaId, Durum);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Adisyon_Acilis')
    CREATE INDEX IX_Adisyon_Acilis ON Adisyonlar (AcilisZamani DESC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_AdisyonMasa_Masa')
    CREATE INDEX IX_AdisyonMasa_Masa ON AdisyonMasalari (MasaId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Kalem_Adisyon')
    CREATE INDEX IX_Kalem_Adisyon ON AdisyonKalemleri (AdisyonId, IptalEdildi);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Odeme_Adisyon')
    CREATE INDEX IX_Odeme_Adisyon ON Odemeler (AdisyonId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Odeme_Zaman')
    CREATE INDEX IX_Odeme_Zaman ON Odemeler (Zaman DESC);
GO

/* --- Finans -------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Gider_Tarih')
    CREATE INDEX IX_Gider_Tarih ON Giderler (Tarih DESC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Gider_Kategori')
    CREATE INDEX IX_Gider_Kategori ON Giderler (Kategori, Tarih);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Bordro_Donem')
    CREATE INDEX IX_Bordro_Donem ON BordroAktarimlari (Baslangic, Bitis, UcretTipi, IptalEdildi);
GO

/* --- Personel ------------------------------------------------------------ */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Puantaj_Tarih')
    CREATE INDEX IX_Puantaj_Tarih ON Puantaj (Tarih DESC);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Puantaj_Personel')
    CREATE INDEX IX_Puantaj_Personel ON Puantaj (PersonelNo, Tarih DESC);
GO


/* ============================================================================
   4. TETİKLEYİCİ — REZERVASYON ÇAKIŞMA KONTROLÜ

   Aynı masaya çakışan saat aralığında ikinci bir rezervasyon eklenmesini veya
   güncellenmesini engeller. Uygulama katmanında bir hata olsa bile çakışan
   kayıt veritabanına giremez.

   Çakışma formülü: iki aralık, her biri diğerinin bitişinden önce başlıyorsa
   çakışır. Varsayılan süre 2 saattir.

   İptal edilmiş (4) ve müşteri gelmemiş (5) rezervasyonlar çakışma
   hesabına dahil edilmez.
   ============================================================================ */

IF OBJECT_ID('TR_Rezervasyon_CakismaKontrol', 'TR') IS NOT NULL
    DROP TRIGGER TR_Rezervasyon_CakismaKontrol;
GO

CREATE TRIGGER TR_Rezervasyon_CakismaKontrol
ON Rezervasyonlar
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted i
        INNER JOIN Rezervasyonlar r
            ON  r.MasaId = i.MasaId
            AND r.RezervasyonId <> i.RezervasyonId
        WHERE i.MasaId IS NOT NULL
          AND i.RezDurum NOT IN (4, 5)
          AND r.RezDurum NOT IN (4, 5)
          AND i.RezZaman < DATEADD(HOUR, 2, r.RezZaman)
          AND r.RezZaman < DATEADD(HOUR, 2, i.RezZaman)
    )
    BEGIN
        RAISERROR('Bu masa seçilen saat aralığında zaten rezerve edilmiş.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END;
GO


/* ============================================================================
   5. SAKLI YORDAM — REZERVASYON ARŞİVLEME

   Belirtilen günden eski ve tamamlanmış (3), iptal edilmiş (4) veya
   müşteri gelmemiş (5) rezervasyonları arşiv tablosuna taşır.

   Beklemede veya onaylı bir rezervasyon eski tarihli bile olsa taşınmaz;
   hâlâ işlem görebilir.

   Kopyalama ve silme tek transaction içindedir — veri iki yerde kalmaz.

   Kullanım:  EXEC sp_RezervasyonArsivle @GunSayisi = 365;
   ============================================================================ */

IF OBJECT_ID('sp_RezervasyonArsivle', 'P') IS NOT NULL
    DROP PROCEDURE sp_RezervasyonArsivle;
GO

CREATE PROCEDURE sp_RezervasyonArsivle
    @GunSayisi INT = 365
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @SinirTarih DATETIME = DATEADD(DAY, -@GunSayisi, GETDATE());

    BEGIN TRANSACTION;

    BEGIN TRY
        INSERT INTO RezervasyonlarArsiv
            (RezervasyonId, RezNo, MusteriId, MasaId, RezZaman,
             KisiSayisi, RezSure, RezDurum, OzelNot)
        SELECT
            RezervasyonId, RezNo, MusteriId, MasaId, RezZaman,
            KisiSayisi, RezSure, RezDurum, OzelNot
        FROM Rezervasyonlar
        WHERE RezZaman < @SinirTarih
          AND RezDurum IN (3, 4, 5);

        DELETE FROM Rezervasyonlar
        WHERE RezZaman < @SinirTarih
          AND RezDurum IN (3, 4, 5);

        COMMIT TRANSACTION;

        SELECT @@ROWCOUNT AS ArsivlenenKayit;
    END TRY
    BEGIN CATCH
        ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO


/* ============================================================================
   KURULUM TAMAMLANDI

   Sıradaki adımlar:
     1. appsettings.json içindeki bağlantı bilgisini kendi sunucu adınıza göre
        güncelleyin.
     2. Uygulamayı başlatın.
     3. Swagger üzerinden POST /api/giris/kurulum ucunu bir kez çağırarak
        başlangıç kullanıcılarını oluşturun. Bu uç kurulumdan sonra
        kaldırılmalı veya devre dışı bırakılmalıdır.
     4. Masa, personel, stok ürünü ve menü tanımlarını arayüzden girin.
   ============================================================================ */


/* ============================================================================
   OPSİYONEL — ÖRNEK BAŞLANGIÇ VERİSİ

   Demo veya test amaçlı hızlı başlangıç için aşağıdaki bloğun yorumunu
   kaldırıp çalıştırabilirsiniz. Üretim kurulumunda kullanmayın.
   ============================================================================ */

/*
-- Masalar
INSERT INTO Masalar (MasaNo, Kapasite, Bolum, Aktiflik) VALUES
    ('M-01', 2, 0, 1), ('M-02', 2, 0, 1), ('M-03', 4, 0, 1),
    ('M-04', 4, 0, 1), ('M-05', 4, 1, 1), ('M-06', 6, 1, 1),
    ('M-07', 6, 1, 1), ('M-08', 8, 2, 1);

-- Personeller (görev: 0 garson, 1 komi, 2 karşılama, 3 mutfak, 4 kasa)
INSERT INTO Personeller (PersonelNo, AdSoyad, Gorev, CalismaDurumu, UcretTipi, UcretTutari) VALUES
    ('P-01', 'Garson 1',   0, 1, 1, 1500),
    ('P-02', 'Garson 2',   0, 1, 1, 1500),
    ('P-03', 'Komi 1',     1, 1, 1, 1100),
    ('P-04', 'Karşılama',  2, 1, 1, 1300),
    ('P-05', 'Aşçı',       3, 1, 2, 45000),
    ('P-06', 'Kasiyer',    4, 1, 1, 1400);

-- Tedarikçi
INSERT INTO Tedarikciler (Ad, Telefon, Aktiflik) VALUES
    ('Örnek Gıda Tedarik', '05550000000', 1);

-- Stok ürünleri (birim: 0 kg, 1 litre, 2 adet, 3 paket, 4 kutu)
INSERT INTO Urunler (UrunKodu, UrunAdi, Kategori, Birim, MevcutMiktar, KritikSeviye, BirimFiyat, TedarikciId, Aktiflik) VALUES
    ('U-001', 'Un',      0, 0, 50, 10, 40,  1, 1),
    ('U-002', 'Kıyma',   0, 0, 20,  5, 300, 1, 1),
    ('U-003', 'Soğan',   0, 0, 15,  3, 20,  1, 1),
    ('U-004', 'Yumurta', 0, 2, 90, 30, 5,   1, 1);

-- Menü ürünü ve reçetesi
INSERT INTO MenuUrunleri (MenuKodu, Ad, Kategori, SatisFiyati, Aciklama, HazirlamaSuresi, Aktiflik) VALUES
    ('MN-001', 'Lahmacun', 1, 90, 'İnce hamur, el açması', 12, 1);

INSERT INTO Receteler (MenuUrunId, UrunId, Miktar)
SELECT m.MenuUrunId, u.UrunId, r.Miktar
FROM MenuUrunleri m
CROSS JOIN (VALUES ('U-001', 0.15), ('U-002', 0.10), ('U-003', 0.05)) AS r(Kod, Miktar)
INNER JOIN Urunler u ON u.UrunKodu = r.Kod
WHERE m.MenuKodu = 'MN-001';
*/
