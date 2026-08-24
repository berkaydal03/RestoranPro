/* ============================================================================
   0003 — OTURUM ÖNBELLEĞİ VE ŞİFRELEME ANAHTARLARI
   ----------------------------------------------------------------------------
   Uygulama durumu konteynerin içinden veritabanına taşınır.

   Önceki durumda:
     - Oturum verisi süreç belleğindeydi (AddDistributedMemoryCache)
     - DataProtection anahtarları konteyner dosya sistemindeydi

   Her ikisi de konteynerle birlikte yok oluyordu; yani her güncellemede
   restorandaki herkes sistemden düşüyordu. İkisi de buraya alınınca uygulama
   durumsuz hale gelir ve "yedek = tek veritabanı" olur.

   DİKKAT: 0001 gibi bu dosya da bir kez uygulandıktan sonra DEĞİŞTİRİLMEZ.
   ============================================================================ */


/* ---------------------------------------------------------------------------
   1. OTURUM ÖNBELLEĞİ

   Şema Microsoft.Extensions.Caching.SqlServer tarafından dayatılır; kolon
   adları ve tipleri kütüphanenin beklediği biçimde olmak zorundadır.
   Id kolonundaki büyük/küçük harf duyarlı harmanlama da kütüphanenin
   gereğidir — oturum anahtarları harf duyarlıdır.
   --------------------------------------------------------------------------- */

IF OBJECT_ID('OturumOnbellegi', 'U') IS NULL
BEGIN
    CREATE TABLE OturumOnbellegi
    (
        Id                         NVARCHAR(449) COLLATE SQL_Latin1_General_CP1_CS_AS NOT NULL,
        Value                      VARBINARY(MAX)   NOT NULL,
        ExpiresAtTime              DATETIMEOFFSET(7) NOT NULL,
        SlidingExpirationInSeconds BIGINT           NULL,
        AbsoluteExpiration         DATETIMEOFFSET(7) NULL,

        CONSTRAINT PK_OturumOnbellegi PRIMARY KEY CLUSTERED (Id ASC)
    );
END
GO

/* Süresi dolmuş kayıtların temizliği bu indeks üzerinden yürür. */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Oturum_ExpiresAtTime')
BEGIN
    CREATE NONCLUSTERED INDEX IX_Oturum_ExpiresAtTime
        ON OturumOnbellegi (ExpiresAtTime ASC);
END
GO


/* ---------------------------------------------------------------------------
   2. DATAPROTECTION ANAHTARLARI

   ASP.NET Core oturum çerezlerini bu anahtarlarla şifreler. Anahtarlar
   kaybolursa mevcut tüm çerezler çözülemez hale gelir ve herkes oturumdan
   düşer. Bu yüzden uygulamayla değil, veriyle birlikte yaşamaları gerekir.

   Kolon adları serbesttir; okuma/yazma Altyapi/SqlXmlDeposu.cs içinde yapılır.
   --------------------------------------------------------------------------- */

IF OBJECT_ID('SifrelemeAnahtarlari', 'U') IS NULL
BEGIN
    CREATE TABLE SifrelemeAnahtarlari
    (
        AnahtarId    INT IDENTITY(1,1) PRIMARY KEY,
        Ad           NVARCHAR(200)  NULL,
        XmlIcerik    NVARCHAR(MAX)  NOT NULL,
        KayitZamani  DATETIME2      NOT NULL DEFAULT SYSUTCDATETIME()
    );
END
GO
