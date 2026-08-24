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

    disari_kopyala "$dosya"

    return 0
}

# Yedeği makinenin dışına kopyalar.
#
# Yedeğin aynı makinede durması, disk bozulması / hırsızlık / yangın
# durumunda hiçbir işe yaramaz. Hedef klasör bir harici diske, ağ sürücüsüne
# ya da bulut istemcisinin (Google Drive, Dropbox) senkronize klasörüne
# bağlanmalıdır.
#
# Kopyalama başarısız olursa yedek yine de alınmış sayılır; ama uyarı
# gözden kaçmayacak biçimde yazılır.
disari_kopyala() {
    local kaynak="$1"
    local hedef="/yedek-kopya"

    if [ ! -d "$hedef" ]; then
        yaz "UYARI: Dış kopya klasörü bağlı değil. Yedek YALNIZCA bu makinede."
        return 1
    fi

    if [ ! -w "$hedef" ]; then
        yaz "UYARI: Dış kopya klasörüne yazılamıyor (izin yok). Yedek YALNIZCA bu makinede."
        return 1
    fi

    if ! cp "$kaynak" "$hedef/" 2>/dev/null; then
        yaz "UYARI: Dış kopya alınamadı. Yedek YALNIZCA bu makinede."
        return 1
    fi

    # Kopyanın gerçekten yazıldığı ve boyutunun tuttuğu doğrulanır; yarım
    # kopyalanmış bir dosyayı "kopyaladım" saymak, hiç kopyalamamaktan kötü.
    local ad boyut_kaynak boyut_hedef
    ad="$(basename "$kaynak")"
    boyut_kaynak="$(stat -c %s "$kaynak" 2>/dev/null || echo 0)"
    boyut_hedef="$(stat -c %s "$hedef/$ad" 2>/dev/null || echo 0)"

    if [ "$boyut_kaynak" != "$boyut_hedef" ] || [ "$boyut_kaynak" = "0" ]; then
        yaz "UYARI: Dış kopya eksik yazılmış (${boyut_hedef}/${boyut_kaynak} bayt)."
        return 1
    fi

    # Dış kopyada da eskiler temizlenir.
    ls -1t "$hedef"/${VERITABANI}-*.bak 2>/dev/null \
        | tail -n +$((SAKLANACAK + 1)) \
        | xargs -r rm -f

    yaz "Dış kopya alındı: ${hedef}/${ad} ($(du -h "$hedef/$ad" | cut -f1))"
    return 0
}

yaz "Başlatıldı. Günlük yedek saati: ${SAAT}:00, saklanacak yedek: ${SAKLANACAK}"

if [ -d /yedek-kopya ] && [ -w /yedek-kopya ]; then
    yaz "Dış kopya klasörü bağlı ve yazılabilir."
else
    yaz "UYARI: Dış kopya klasörü kullanılamıyor — yedekler yalnızca bu makinede tutulacak."
fi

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
