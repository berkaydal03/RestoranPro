#!/usr/bin/env bash
#
# OTOMATİK GECELİK YEDEK
#
# Bu betik KONTEYNER İÇİNDE çalışır (yedekleyici servisi). Elle çalıştırılmaz;
# elle yedek almak için betikler/yedek-al.sh kullanılır.
#
# Her gün belirlenen saatte veritabanının yedeğini alır. Kurulum anında bir kez
# hemen yedek alır: böylece "yedekleme çalışıyor mu" sorusu aylar sonra değil,
# ilk gün cevaplanır.

set -uo pipefail

VERITABANI="${VERITABANI_ADI:-RestoranDB}"
SUNUCU="${VERITABANI_SUNUCU:-veritabani}"
SAAT="${YEDEK_SAATI:-04}"
SAKLANACAK="${SAKLANACAK_ADET:-14}"
HEMEN="${ILK_YEDEK_HEMEN:-true}"

SQLCMD="/opt/mssql-tools18/bin/sqlcmd"

yaz() {
    echo "[yedekleyici $(date '+%Y-%m-%d %H:%M:%S')] $*"
}

yedek_al() {
    local damga dosya
    damga="$(date +%Y%m%d-%H%M%S)"
    dosya="/yedekler/${VERITABANI}-${damga}.bak"

    yaz "Yedek alınıyor: ${dosya}"

    if ! "$SQLCMD" -S "$SUNUCU" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -Q \
        "BACKUP DATABASE [${VERITABANI}] TO DISK = N'${dosya}' WITH INIT, FORMAT, CHECKSUM;" ; then
        yaz "HATA: yedek alınamadı."
        return 1
    fi

    # Okunabilirlik doğrulanır. Bozuk bir yedeği "aldım" sanmak, hiç almamaktan
    # daha tehlikelidir — çünkü lazım olduğu gün öğrenilir.
    if ! "$SQLCMD" -S "$SUNUCU" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -Q \
        "RESTORE VERIFYONLY FROM DISK = N'${dosya}' WITH CHECKSUM;" ; then
        yaz "HATA: yedek doğrulanamadı — dosya bozuk olabilir."
        return 1
    fi

    # Eskiler temizlenir.
    ls -1t /yedekler/${VERITABANI}-*.bak 2>/dev/null \
        | tail -n +$((SAKLANACAK + 1)) \
        | xargs -r rm -f

    yaz "Yedek tamam. Saklanan yedek sayısı: $(ls -1 /yedekler/${VERITABANI}-*.bak 2>/dev/null | wc -l)"
    return 0
}

yaz "Başlatıldı. Günlük yedek saati: ${SAAT}:00, saklanacak yedek: ${SAKLANACAK}"

# Veritabanının hazır olmasını bekle.
for i in $(seq 1 60); do
    if "$SQLCMD" -S "$SUNUCU" -U sa -P "$MSSQL_SA_PASSWORD" -C -b -Q "SELECT 1;" > /dev/null 2>&1; then
        break
    fi
    sleep 5
done

if [ "$HEMEN" = "true" ]; then
    yaz "Kurulum yedeği alınıyor (ILK_YEDEK_HEMEN=true)."
    yedek_al || true
fi

while true; do
    simdi="$(date +%s)"
    hedef="$(date -d "today ${SAAT}:00:00" +%s)"

    if [ "$hedef" -le "$simdi" ]; then
        hedef="$(date -d "tomorrow ${SAAT}:00:00" +%s)"
    fi

    bekle=$((hedef - simdi))
    yaz "Sıradaki yedek: $(date -d "@${hedef}" '+%Y-%m-%d %H:%M') (${bekle} sn sonra)"

    sleep "$bekle"
    yedek_al || true
done
