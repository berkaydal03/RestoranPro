/* ============================================================================
   0002 — BORDRO ÜCRET TİPİ AYRIMI
   ----------------------------------------------------------------------------
   1. Saatlik ücret tipi kaldırıldı. Artık yalnızca iki tip var:
      1 = Günlük, 2 = Aylık. Eski 0 (Saatlik) kayıtları günlüğe çevrilir.

   2. BordroAktarimlari tablosuna UcretTipi kolonu eklendi. Günlük ve aylık
      bordro ayrı ayrı gidere aktarıldığı için mükerrer aktarım kontrolü de
      ücret tipi bazında yapılır.

   NOT: Bu göçten önce yapılmış aktarımlar günlük + aylık personeli tek kalemde
   içeriyordu; ayrıştırılamadıkları için "Günlük" olarak işaretlenirler.

   Bu betiğin içeriği 0001'de de mevcuttur (şema dosyasına geri işlenmişti).
   Sıfırdan kurulumlarda tüm adımlar no-op olarak geçer; yalnızca 0001 öncesi
   kurulmuş veritabanlarında gerçek iş yapar. Guard'lar bu yüzden korunmuştur.
   ============================================================================ */


SET NOCOUNT ON;
GO


/* ---------------------------------------------------------------------------
   1. PERSONELLER — saatlik ücret tipini kaldır
   --------------------------------------------------------------------------- */

UPDATE Personeller
SET UcretTipi = 1
WHERE UcretTipi = 0;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Personel_UcretTipi')
BEGIN
    ALTER TABLE Personeller
        ADD CONSTRAINT CK_Personel_UcretTipi CHECK (UcretTipi IN (1, 2));
END
GO


/* ---------------------------------------------------------------------------
   2. BORDROAKTARIMLARI — ücret tipi kolonu
   --------------------------------------------------------------------------- */

IF COL_LENGTH('BordroAktarimlari', 'UcretTipi') IS NULL
BEGIN
    ALTER TABLE BordroAktarimlari
        ADD UcretTipi INT NOT NULL CONSTRAINT DF_Bordro_UcretTipi DEFAULT 1;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Bordro_UcretTipi')
BEGIN
    ALTER TABLE BordroAktarimlari
        ADD CONSTRAINT CK_Bordro_UcretTipi CHECK (UcretTipi IN (1, 2));
END
GO

/* Mükerrer aktarım kontrolü artık ücret tipini de filtreliyor. */
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Bordro_Donem')
    DROP INDEX IX_Bordro_Donem ON BordroAktarimlari;
GO

CREATE INDEX IX_Bordro_Donem
    ON BordroAktarimlari (Baslangic, Bitis, UcretTipi, IptalEdildi);
