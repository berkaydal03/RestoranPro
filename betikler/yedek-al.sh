#!/usr/bin/env bash
#
# VERİTABANI YEDEĞİ ALIR
#
#   ./betikler/yedek-al.sh
#
# Yedek, veritabanı konteynerindeki /yedekler klasörüne yazılır. Bu klasör
# "yedekler" adlı kalıcı bir Docker birimidir; veri biriminden ayrıdır, yani
# veri birimi bozulsa bile yedekler yerinde kalır.
#
# NOT: Yedeği aynı makinede tutmak tek başına yeterli değildir. Makine
# tamamen kaybolursa yedek de kaybolur. Gerçek kurulumda bu dosyaların
# düzenli olarak BAŞKA bir yere kopyalanması gerekir.

set -euo pipefail

# Git Bash yol dönüşümünü kapatır (Linux'ta etkisizdir).
export MSYS_NO_PATHCONV=1

KOK="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$KOK"

SAKLANACAK_ADET="${SAKLANACAK_ADET:-14}"
VERITABANI="RestoranDB"

if [ ! -f .env ]; then
    echo "HATA: .env dosyası bulunamadı." >&2
    exit 1
fi

SA_SIFRE="$(grep '^SA_SIFRE=' .env | cut -d= -f2-)"

if [ -z "$SA_SIFRE" ]; then
    echo "HATA: .env içinde SA_SIFRE tanımlı değil." >&2
    exit 1
fi

DAMGA="$(date +%Y%m%d-%H%M%S)"
DOSYA="/yedekler/${VERITABANI}-${DAMGA}.bak"

# Yedek klasörünün sahipliği. Yeni oluşturulan bir Docker birimi root'a ait
# olur, SQL Server ise mssql kullanıcısıyla çalışır ve içine yazamaz. Bu adım
# tekrar çalıştırılabilir; zaten doğruysa hiçbir şey değiştirmez.
docker compose exec -T -u root veritabani \
    bash -c "mkdir -p /yedekler && chown mssql:mssql /yedekler" > /dev/null

echo "Yedek alınıyor: ${DOSYA}"

# NOT: COMPRESSION kullanılmıyor — SQL Server Express sürümü desteklemiyor.
docker compose exec -T veritabani /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P "$SA_SIFRE" -C -b -Q \
    "BACKUP DATABASE [${VERITABANI}] TO DISK = N'${DOSYA}' WITH INIT, FORMAT, CHECKSUM, STATS = 20;"

# Yedeğin okunabilir olduğu doğrulanır. Alınamamış ya da bozuk bir yedeği
# "yedek aldım" sanmak, hiç yedek almamaktan daha tehlikelidir.
echo "Yedek doğrulanıyor..."
docker compose exec -T veritabani /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P "$SA_SIFRE" -C -b -Q \
    "RESTORE VERIFYONLY FROM DISK = N'${DOSYA}' WITH CHECKSUM;"

# Eski yedekler temizlenir.
echo "Eski yedekler temizleniyor (son ${SAKLANACAK_ADET} tanesi tutulur)..."
docker compose exec -T veritabani bash -c \
    "ls -1t /yedekler/${VERITABANI}-*.bak 2>/dev/null | tail -n +$((SAKLANACAK_ADET + 1)) | xargs -r rm -f"

echo
echo "Mevcut yedekler:"
docker compose exec -T veritabani bash -c "ls -lh /yedekler/*.bak 2>/dev/null || echo '  (yok)'"

echo
echo "TAMAM."
