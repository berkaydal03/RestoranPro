#!/usr/bin/env bash
#
# VERİTABANI KURULUMU — UYGULAMA İÇİN YETKİSİ SINIRLI HESAP
#
# Bu betik KONTEYNER İÇİNDE, uygulamadan önce bir kez çalışır ve biter
# (veritabani-kurulum servisi). Elle çalıştırılmaz.
#
# NEDEN VAR:
# Uygulama önceden veritabanına "sa" ile bağlanıyordu. sa, SQL Server'ın
# tamamının sahibidir: bütün veritabanlarını okur, siler, yeni oturum açma
# bilgisi üretir, işletim sistemi komutu çalıştırabilir. Uygulamada bulunacak
# tek bir açık, restoranın verisini değil SUNUCUNUN TAMAMINI kaybettirirdi.
#
# Artık uygulama yalnızca kendi veritabanının sahibi olan ayrı bir hesapla
# bağlanır. Bu hesap RestoranDB içinde her şeyi yapabilir (şema göçleri bunu
# gerektirir) ama sunucudaki diğer veritabanlarına, oturum açma bilgilerine ve
# sunucu ayarlarına DOKUNAMAZ.
#
# Betik defalarca çalıştırılabilir: var olanı yeniden oluşturmaz, yalnızca
# eksikse tamamlar. Mevcut bir kurulumda da güvenle çalışır.

set -uo pipefail

VERITABANI="${VERITABANI_ADI:-RestoranDB}"
SUNUCU="${VERITABANI_SUNUCU:-veritabani}"
UYGULAMA_KULLANICI="${UYGULAMA_DB_KULLANICI:-restoran_uygulama}"

SQLCMD="/opt/mssql-tools18/bin/sqlcmd"

yaz() {
    echo "[db-kurulum $(date '+%Y-%m-%d %H:%M:%S')] $*"
}

if [ -z "${UYGULAMA_DB_SIFRE:-}" ]; then
    yaz "HATA: UYGULAMA_DB_SIFRE tanimli degil. .env dosyasina ekleyin."
    exit 1
fi

# SQL dizgi sabitine girecek degerlerde tek tirnak ikilenir; aksi halde
# sifredeki bir tirnak komutu bolebilir.
sql_kacis() {
    printf '%s' "$1" | sed "s/'/''/g"
}

SIFRE_SQL="$(sql_kacis "$UYGULAMA_DB_SIFRE")"
KULLANICI_SQL="$(sql_kacis "$UYGULAMA_KULLANICI")"
VERITABANI_SQL="$(sql_kacis "$VERITABANI")"

yaz "SQL Server bekleniyor..."

for i in $(seq 1 60); do
    if "$SQLCMD" -S "$SUNUCU" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -Q "SELECT 1;" > /dev/null 2>&1; then
        break
    fi
    sleep 5
done

if ! "$SQLCMD" -S "$SUNUCU" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -Q "SELECT 1;" > /dev/null 2>&1; then
    yaz "HATA: SQL Server'a ulasilamadi."
    exit 1
fi

yaz "Veritabani ve uygulama hesabi hazirlaniyor: ${VERITABANI} / ${UYGULAMA_KULLANICI}"

# Veritabanini burada olusturuyoruz. Uygulamanin hesabi sunucu duzeyinde
# CREATE DATABASE yetkisine sahip DEGIL; olsaydi "yalnizca kendi veritabani"
# sinirinin bir anlami kalmazdi.
if ! "$SQLCMD" -S "$SUNUCU" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -Q "
SET NOCOUNT ON;

IF DB_ID(N'${VERITABANI_SQL}') IS NULL
BEGIN
    DECLARE @olustur nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(N'${VERITABANI_SQL}');
    EXEC sp_executesql @olustur;
END

IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'${KULLANICI_SQL}')
BEGIN
    DECLARE @ekle nvarchar(max) =
        N'CREATE LOGIN ' + QUOTENAME(N'${KULLANICI_SQL}') +
        N' WITH PASSWORD = N''${SIFRE_SQL}'', CHECK_POLICY = ON';
    EXEC sp_executesql @ekle;
END
ELSE
BEGIN
    -- .env icindeki sifre degistirilmisse hesap ona uydurulur; aksi halde
    -- sifre degisikligi sessizce etkisiz kalir ve uygulama aciklanamayan
    -- bir 'giris basarisiz' hatasiyla acilmaz.
    DECLARE @guncelle nvarchar(max) =
        N'ALTER LOGIN ' + QUOTENAME(N'${KULLANICI_SQL}') +
        N' WITH PASSWORD = N''${SIFRE_SQL}''';
    EXEC sp_executesql @guncelle;
END
" ; then
    yaz "HATA: veritabani veya oturum acma bilgisi olusturulamadi."
    exit 1
fi

# Kullanici eslemesi ve yetki, veritabaninin KENDI icinde verilir.
if ! "$SQLCMD" -S "$SUNUCU" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -d "$VERITABANI" -Q "
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'${KULLANICI_SQL}')
BEGIN
    DECLARE @kullanici nvarchar(max) =
        N'CREATE USER ' + QUOTENAME(N'${KULLANICI_SQL}') +
        N' FOR LOGIN ' + QUOTENAME(N'${KULLANICI_SQL}');
    EXEC sp_executesql @kullanici;
END

-- db_owner: sema gocleri tablo/indeks/tetikleyici olusturur, bunun icin
-- gerekli. Yetki YALNIZCA bu veritabaniyla sinirli.
DECLARE @rol nvarchar(max) =
    N'ALTER ROLE db_owner ADD MEMBER ' + QUOTENAME(N'${KULLANICI_SQL}');
EXEC sp_executesql @rol;
" ; then
    yaz "HATA: uygulama kullanicisi veritabanina eklenemedi."
    exit 1
fi

yaz "Tamam. Uygulama artik '${UYGULAMA_KULLANICI}' hesabiyla baglanacak."
