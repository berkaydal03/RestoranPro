/* ============================================================================
   ÖRNEK MENÜ + STOK + REÇETE VERİSİ

   Karışık bir demo menü kurar: başlangıç, ana yemek, tatlı, sıcak ve soğuk
   içecek. Her menü ürününün reçetesi vardır; böylece maliyet, kâr marjı ve
   kâr/zarar raporları gerçek veriyle çalışır.

     - 24 stok kalemi (hammadde)      -> Urunler
     - 18 menü ürünü                  -> MenuUrunleri
     - Tüm menü ürünleri için reçete  -> Receteler

   Betik tekrar tekrar çalıştırılabilir; var olan kayıtları çoğaltmaz.
   Kodlar H-xxx / MN-1xx önekiyle ayrıldığı için veritabani.sql içindeki
   opsiyonel demo verisiyle (U-xxx / MN-001) çakışmaz.

   Enum karşılıkları
     UrunKategorisi : 0 Gida, 1 Icecek, 2 Temizlik, 3 Sarf, 4 Diger
     Birim          : 0 Kilogram, 1 Litre, 2 Adet, 3 Paket, 4 Kutu
     MenuKategorisi : 0 Baslangic, 1 AnaYemek, 2 Tatli, 3 SicakIcecek,
                      4 SogukIcecek, 5 Diger
   ============================================================================ */

USE RestoranDB;
GO

SET NOCOUNT ON;
GO


/* ---------------------------------------------------------------------------
   1. TEDARİKÇİ
   --------------------------------------------------------------------------- */

IF NOT EXISTS (SELECT 1 FROM Tedarikciler WHERE Ad = N'Merkez Gıda Tedarik')
BEGIN
    INSERT INTO Tedarikciler (Ad, Telefon, Aktiflik)
    VALUES (N'Merkez Gıda Tedarik', N'05320001122', 1);
END
GO


/* ---------------------------------------------------------------------------
   2. STOK KALEMLERİ (HAMMADDE)

   BirimFiyat maliyet hesabının tek kaynağıdır; boş bırakılırsa ilgili menü
   ürününün maliyeti 0 çıkar ve kâr marjı yanlış görünür.

   Adet / Paket / Kutu birimli kalemler reçetede ondalık miktar kabul etmez
   (MenuController.ReceteKaydet doğrulaması). Gramla kullanılan her şey bu
   yüzden Kilogram olarak tanımlanmıştır.
   --------------------------------------------------------------------------- */

DECLARE @TedarikciId INT =
    (SELECT TOP 1 TedarikciId FROM Tedarikciler WHERE Ad = N'Merkez Gıda Tedarik');

INSERT INTO Urunler (UrunKodu, UrunAdi, Kategori, Birim, MevcutMiktar, KritikSeviye, BirimFiyat, TedarikciId, Aktiflik)
SELECT v.Kod, v.Ad, v.Kategori, v.Birim, v.Mevcut, v.Kritik, v.Fiyat, @TedarikciId, 1
FROM (VALUES
    -- Et ve tavuk
    (N'H-001', N'Dana Antrikot',      0, 0,  40.00,  8.00, 850.00),
    (N'H-002', N'Dana Kıyma',         0, 0,  35.00, 10.00, 420.00),
    (N'H-003', N'Tavuk Göğsü',        0, 0,  50.00, 12.00, 220.00),
    -- Sebze ve bakliyat
    (N'H-004', N'Patates',            0, 0, 120.00, 25.00,  22.00),
    (N'H-005', N'Soğan',              0, 0,  80.00, 15.00,  18.00),
    (N'H-006', N'Domates',            0, 0,  45.00, 10.00,  35.00),
    (N'H-007', N'Marul',              0, 0,  20.00,  5.00,  45.00),
    (N'H-008', N'Kırmızı Mercimek',   0, 0,  30.00,  8.00,  55.00),
    (N'H-009', N'Pirinç',             0, 0,  60.00, 15.00,  60.00),
    (N'H-010', N'Makarna',            0, 0,  40.00, 10.00,  48.00),
    -- Süt ürünleri ve yağ
    (N'H-011', N'Tereyağı',           0, 0,  25.00,  5.00, 340.00),
    (N'H-012', N'Zeytinyağı',         0, 1,  30.00,  6.00, 260.00),
    (N'H-013', N'Süt',                0, 1,  80.00, 20.00,  42.00),
    (N'H-014', N'Krema',              0, 1,  25.00,  6.00, 120.00),
    (N'H-015', N'Kaşar Peyniri',      0, 0,  20.00,  5.00, 380.00),
    -- Fırın ve tatlı
    (N'H-016', N'Un',                 0, 0,  70.00, 15.00,  32.00),
    (N'H-017', N'Toz Şeker',          0, 0,  50.00, 10.00,  45.00),
    (N'H-018', N'Yumurta',            0, 2, 300.00, 60.00,   6.00),
    (N'H-019', N'Kuvertür Çikolata',  0, 0,  15.00,  4.00, 520.00),
    (N'H-020', N'Hamburger Ekmeği',   0, 2, 150.00, 40.00,  12.00),
    -- İçecek
    (N'H-021', N'Kola 330 ml',        1, 2, 240.00, 60.00,  18.00),
    (N'H-022', N'Ayran 300 ml',       1, 2, 180.00, 50.00,  12.00),
    (N'H-023', N'Çay',                1, 0,  10.00,  2.00, 280.00),
    (N'H-024', N'Kahve Çekirdeği',    1, 0,   8.00,  2.00, 650.00)
) AS v(Kod, Ad, Kategori, Birim, Mevcut, Kritik, Fiyat)
WHERE NOT EXISTS (SELECT 1 FROM Urunler u WHERE u.UrunKodu = v.Kod);
GO


/* ---------------------------------------------------------------------------
   3. MENÜ ÜRÜNLERİ
   --------------------------------------------------------------------------- */

INSERT INTO MenuUrunleri (MenuKodu, Ad, Kategori, SatisFiyati, Aciklama, HazirlamaSuresi, Aktiflik)
SELECT v.Kod, v.Ad, v.Kategori, v.Fiyat, v.Aciklama, v.Sure, 1
FROM (VALUES
    -- Başlangıç
    (N'MN-101', N'Mercimek Çorbası',        0,  85.00, N'Tereyağı ve pul biberle servis edilir.',        10),
    (N'MN-102', N'Sezar Salata',            0, 145.00, N'Izgara tavuk, marul, kaşar ve sezar sos.',      12),
    (N'MN-103', N'Peynir Tabağı',           0, 165.00, N'Seçilmiş peynirler, zeytinyağı ile.',            8),
    -- Ana yemek
    (N'MN-104', N'Dana Antrikot 300 gr',    1, 890.00, N'Izgara antrikot, tereyağlı patates eşliğinde.', 25),
    (N'MN-105', N'Izgara Köfte',            1, 320.00, N'Ev yapımı köfte, patates kızartması ile.',      20),
    (N'MN-106', N'Tavuk Şinitzel',          1, 285.00, N'Çıtır kaplama tavuk göğsü, patates ile.',       18),
    (N'MN-107', N'Cheeseburger',            1, 340.00, N'150 gr köfte, kaşar, marul, domates, patates.', 15),
    (N'MN-108', N'Kremalı Tavuklu Makarna', 1, 265.00, N'Krema soslu makarna, ızgara tavuk ve kaşar.',   16),
    (N'MN-109', N'Tavuklu Pilav',           1, 195.00, N'Tereyağlı pirinç pilavı, ızgara tavuk.',        14),
    (N'MN-110', N'Etli Güveç',              1, 380.00, N'Fırında dana eti, mevsim sebzeleri.',           30),
    -- Tatlı
    (N'MN-111', N'Çikolatalı Sufle',        2, 155.00, N'Akışkan çikolata dolgulu, sıcak servis.',       14),
    (N'MN-112', N'Sütlaç',                  2, 110.00, N'Fırınlanmış geleneksel sütlaç.',                 5),
    (N'MN-113', N'Profiterol',              2, 135.00, N'Çikolata soslu, kremalı profiterol.',            6),
    -- Sıcak içecek
    (N'MN-114', N'Türk Kahvesi',            3,  75.00, N'Közde pişirilmiş, lokum ile.',                   8),
    (N'MN-115', N'Çay',                     3,  30.00, N'Demlikte, ince belli bardakta.',                 4),
    (N'MN-116', N'Latte',                   3,  95.00, N'Espresso ve buharla ısıtılmış süt.',             5),
    -- Soğuk içecek
    (N'MN-117', N'Kola 330 ml',             4,  65.00, N'Soğuk servis, kutu.',                            2),
    (N'MN-118', N'Ayran 300 ml',            4,  45.00, N'Ev yapımı, köpüklü.',                            2)
) AS v(Kod, Ad, Kategori, Fiyat, Aciklama, Sure)
WHERE NOT EXISTS (SELECT 1 FROM MenuUrunleri m WHERE m.MenuKodu = v.Kod);
GO


/* ---------------------------------------------------------------------------
   4. REÇETELER

   Miktarlar bir porsiyon içindir. Birimi Kilogram/Litre olan kalemlerde
   ondalık, Adet olanlarda tam sayı kullanılır.
   --------------------------------------------------------------------------- */

INSERT INTO Receteler (MenuUrunId, UrunId, Miktar)
SELECT m.MenuUrunId, u.UrunId, v.Miktar
FROM (VALUES
    -- MN-101 Mercimek Çorbası
    (N'MN-101', N'H-008', 0.0800), (N'MN-101', N'H-005', 0.0200), (N'MN-101', N'H-011', 0.0100),
    -- MN-102 Sezar Salata
    (N'MN-102', N'H-007', 0.0800), (N'MN-102', N'H-003', 0.0800),
    (N'MN-102', N'H-015', 0.0200), (N'MN-102', N'H-012', 0.0100),
    -- MN-103 Peynir Tabağı
    (N'MN-103', N'H-015', 0.1500), (N'MN-103', N'H-012', 0.0100),
    -- MN-104 Dana Antrikot 300 gr
    (N'MN-104', N'H-001', 0.3000), (N'MN-104', N'H-004', 0.1500), (N'MN-104', N'H-011', 0.0200),
    -- MN-105 Izgara Köfte
    (N'MN-105', N'H-002', 0.1800), (N'MN-105', N'H-005', 0.0300),
    (N'MN-105', N'H-016', 0.0100), (N'MN-105', N'H-004', 0.1200),
    -- MN-106 Tavuk Şinitzel
    (N'MN-106', N'H-003', 0.2000), (N'MN-106', N'H-016', 0.0300),
    (N'MN-106', N'H-018', 1.0000), (N'MN-106', N'H-004', 0.1500),
    -- MN-107 Cheeseburger
    (N'MN-107', N'H-002', 0.1500), (N'MN-107', N'H-020', 1.0000),
    (N'MN-107', N'H-015', 0.0300), (N'MN-107', N'H-006', 0.0300),
    (N'MN-107', N'H-007', 0.0200), (N'MN-107', N'H-004', 0.1500),
    -- MN-108 Kremalı Tavuklu Makarna
    (N'MN-108', N'H-010', 0.1200), (N'MN-108', N'H-003', 0.1000),
    (N'MN-108', N'H-014', 0.0800), (N'MN-108', N'H-015', 0.0200),
    -- MN-109 Tavuklu Pilav
    (N'MN-109', N'H-009', 0.1200), (N'MN-109', N'H-003', 0.1200), (N'MN-109', N'H-011', 0.0150),
    -- MN-110 Etli Güveç
    (N'MN-110', N'H-001', 0.1500), (N'MN-110', N'H-005', 0.0500),
    (N'MN-110', N'H-006', 0.0800), (N'MN-110', N'H-004', 0.1000),
    -- MN-111 Çikolatalı Sufle
    (N'MN-111', N'H-019', 0.0600), (N'MN-111', N'H-011', 0.0200), (N'MN-111', N'H-018', 2.0000),
    (N'MN-111', N'H-017', 0.0300), (N'MN-111', N'H-016', 0.0200),
    -- MN-112 Sütlaç
    (N'MN-112', N'H-013', 0.2500), (N'MN-112', N'H-009', 0.0300), (N'MN-112', N'H-017', 0.0400),
    -- MN-113 Profiterol
    (N'MN-113', N'H-016', 0.0400), (N'MN-113', N'H-018', 1.0000), (N'MN-113', N'H-013', 0.1000),
    (N'MN-113', N'H-019', 0.0400), (N'MN-113', N'H-017', 0.0300),
    -- MN-114 Türk Kahvesi
    (N'MN-114', N'H-024', 0.0080), (N'MN-114', N'H-017', 0.0050),
    -- MN-115 Çay
    (N'MN-115', N'H-023', 0.0040),
    -- MN-116 Latte
    (N'MN-116', N'H-024', 0.0120), (N'MN-116', N'H-013', 0.2000),
    -- MN-117 Kola 330 ml
    (N'MN-117', N'H-021', 1.0000),
    -- MN-118 Ayran 300 ml
    (N'MN-118', N'H-022', 1.0000)
) AS v(MenuKodu, UrunKodu, Miktar)
INNER JOIN MenuUrunleri m ON m.MenuKodu = v.MenuKodu
INNER JOIN Urunler      u ON u.UrunKodu = v.UrunKodu
WHERE NOT EXISTS (
    SELECT 1 FROM Receteler r
    WHERE r.MenuUrunId = m.MenuUrunId AND r.UrunId = u.UrunId
);
GO


/* ---------------------------------------------------------------------------
   5. KONTROL — maliyet ve kâr marjı özeti

   Uygulamadaki hesabın (MenuDeposu) aynısı:
       Maliyet  = SUM(Recete.Miktar * Urun.BirimFiyat)
       KarMarji = (SatisFiyati - Maliyet) / SatisFiyati * 100
   --------------------------------------------------------------------------- */

SELECT
    m.MenuKodu,
    m.Ad,
    CASE m.Kategori
        WHEN 0 THEN N'Başlangıç'    WHEN 1 THEN N'Ana Yemek'
        WHEN 2 THEN N'Tatlı'        WHEN 3 THEN N'Sıcak İçecek'
        WHEN 4 THEN N'Soğuk İçecek' ELSE N'Diğer'
    END                                                         AS Kategori,
    m.SatisFiyati,
    CAST(ISNULL(h.Maliyet, 0) AS DECIMAL(10,2))                 AS Maliyet,
    CAST(m.SatisFiyati - ISNULL(h.Maliyet, 0) AS DECIMAL(10,2)) AS KarTutari,
    CAST(CASE WHEN m.SatisFiyati > 0
              THEN (m.SatisFiyati - ISNULL(h.Maliyet, 0)) / m.SatisFiyati * 100
              ELSE 0 END AS DECIMAL(5,1))                       AS KarMarjiYuzde,
    ISNULL(h.MalzemeSayisi, 0)                                  AS MalzemeSayisi
FROM MenuUrunleri m
LEFT JOIN (
    SELECT r.MenuUrunId,
           SUM(r.Miktar * ISNULL(u.BirimFiyat, 0)) AS Maliyet,
           COUNT(*)                                AS MalzemeSayisi
    FROM Receteler r
    INNER JOIN Urunler u ON u.UrunId = r.UrunId
    GROUP BY r.MenuUrunId
) AS h ON h.MenuUrunId = m.MenuUrunId
WHERE m.MenuKodu LIKE N'MN-1%'
ORDER BY m.Kategori, m.MenuKodu;
GO
