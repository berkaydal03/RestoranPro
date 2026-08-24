#!/usr/bin/env bash
#
# YEDEKTEN GERİ YÜKLER
#
#   ./betikler/yedek-geri-yukle.sh                       → yedekleri listeler
#   ./betikler/yedek-geri-yukle.sh RestoranDB-20260824-193000.bak
#
# DİKKAT: Geri yükleme mevcut veritabanının ÜZERİNE yazar. O andaki tüm veri
# kaybolur ve yedekteki hâle dönülür.
#
# Bu betiği yılda bir kez, gerçek bir ihtiyaç olmadan da çalıştırın.
# Denenmemiş yedek, yedek sayılmaz.

set -euo pipefail

export MSYS_NO_PATHCONV=1

KOK="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$KOK"

VERITABANI="RestoranDB"

if [ ! -f .env ]; then
    echo "HATA: .env dosyası bulunamadı." >&2
    exit 1
fi

SA_SIFRE="$(grep '^SA_SIFRE=' .env | cut -d= -f2-)"

# Dosya verilmediyse mevcut yedekleri listele ve çık.
if [ $# -lt 1 ]; then
    echo "YEREL YEDEKLER (bu makinede):"
    docker compose exec -T veritabani bash -c "ls -lh /yedekler/*.bak 2>/dev/null || echo '  (yok)'" < /dev/null
    echo
    echo "DIŞ KOPYALAR (harici disk / bulut klasörü):"
    docker compose exec -T veritabani bash -c "ls -lh /yedek-kopya/*.bak 2>/dev/null || echo '  (yok)'" < /dev/null
    echo
    echo "Kullanım: $0 <dosya-adi.bak>"
    echo "Dosya her iki yerde de aranır; makine değiştiyse dış kopyadan da"
    echo "doğrudan geri yükleyebilirsin."
    exit 0
fi

# Dosya önce yerel yedeklerde, bulunamazsa dış kopyada aranır. Felaket sonrası
# yeni kurulumda yerel klasör boş olur; dosya buluttan gelen kopyadadır.
AD="$(basename "$1")"

if docker compose exec -T veritabani test -f "/yedekler/${AD}" < /dev/null 2>/dev/null; then
    DOSYA="/yedekler/${AD}"
    echo "Kaynak: yerel yedek"
elif docker compose exec -T veritabani test -f "/yedek-kopya/${AD}" < /dev/null 2>/dev/null; then
    DOSYA="/yedek-kopya/${AD}"
    echo "Kaynak: dış kopya"
else
    echo "HATA: '${AD}' ne yerel yedeklerde ne de dış kopyada bulunamadı." >&2
    echo "Mevcutları görmek için dosya adı vermeden çalıştır: $0" >&2
    exit 1
fi

echo "Geri yüklenecek: ${DOSYA}"
echo
echo "!!! MEVCUT VERİTABANININ ÜZERİNE YAZILACAK !!!"

# NOT: Yukarıdaki docker komutlarına "< /dev/null" verilmesi şart. Aksi halde
# standart girdiyi tüketip aşağıdaki onayın okunmasını engelliyorlar; betik de
# sessizce "Vazgeçildi" deyip çıkıyor. Gerçek bir kurtarma anında bu, işlemin
# yapıldığını sanmanıza yol açar.
if [ "${ONAYLANDI:-hayir}" = "evet" ]; then
    echo "(ONAYLANDI=evet verildiği için onay sorulmadı)"
else
    echo "Devam etmek için 'evet' yazın:"
    read -r ONAY

    if [ "$ONAY" != "evet" ]; then
        echo "Vazgeçildi."
        exit 1
    fi
fi

# Uygulama durdurulur: açık bağlantılar geri yüklemeyi engeller ve yarıda
# kesilen bir işlem veritabanını kullanılamaz halde bırakabilir.
echo "Uygulama durduruluyor..."
docker compose stop uygulama > /dev/null

echo "Geri yükleniyor..."
docker compose exec -T veritabani /opt/mssql-tools18/bin/sqlcmd \
    -S localhost -U sa -P "$SA_SIFRE" -C -b -Q \
    "ALTER DATABASE [${VERITABANI}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
     RESTORE DATABASE [${VERITABANI}] FROM DISK = N'${DOSYA}' WITH REPLACE, STATS = 20;
     ALTER DATABASE [${VERITABANI}] SET MULTI_USER;"

echo "Uygulama başlatılıyor..."
docker compose start uygulama > /dev/null

echo "Sağlık kontrolü bekleniyor..."
for i in $(seq 1 45); do
    if curl -fsS http://localhost:8080/saglik > /dev/null 2>&1; then
        echo "Uygulama ayakta."
        break
    fi
    sleep 2
done

echo
echo "TAMAM."
