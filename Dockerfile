# =============================================================================
#  RESTORAN YÖNETİM SİSTEMİ — UYGULAMA İMAJI
# =============================================================================
#  İki aşamalı derleme kullanılır: .NET SDK (~800 MB) yalnızca derleme için
#  gerekir, çalışma zamanında gereksizdir. Sonuç imaj yalnızca ASP.NET çalışma
#  zamanını ve yayınlanmış çıktıyı taşır.
# =============================================================================


# -----------------------------------------------------------------------------
#  1. AŞAMA — DERLEME
# -----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS derleme
WORKDIR /kaynak

# Önce yalnızca proje dosyası kopyalanır. Böylece paket listesi değişmediği
# sürece Docker restore katmanını önbellekten kullanır; kod değişikliğinde
# paketler yeniden indirilmez.
COPY RestoranPro.csproj .
RUN dotnet restore RestoranPro.csproj

# Kaynak kodun tamamı bu adımda gelir.
COPY . .
# Proje açıkça belirtilir. Aksi halde çözüm dosyası (.sln) seçilir ve o da
# test projesine referans verir; test klasörü ise imaja alınmadığı için
# derleme "proje bulunamadı" diye kırılır.
RUN dotnet publish RestoranPro.csproj -c Release -o /uygulama --no-restore


# -----------------------------------------------------------------------------
#  2. AŞAMA — ÇALIŞMA
# -----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS calisma
WORKDIR /uygulama

# Sağlık kontrolünün /saglik ucunu çağırabilmesi için gerekli. Temel imajda
# curl bulunmuyor. Kullanıcı değişiminden ÖNCE kurulmalı; sonrasında root
# yetkisi kalmaz. Paket listesi aynı katmanda siliniyor ki imajda yer kaplamasın.
USER root
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=derleme /uygulama .

# Kayıt klasörü. Uygulama root olmayan kullanıcıyla çalıştığı için klasörün
# sahipliği ona verilir; aksi halde dosya açamaz. Boş bir adlandırılmış birim
# buraya bağlandığında Docker mevcut klasörün sahipliğini korur.
RUN mkdir -p /gunlukler && chown -R $APP_UID:$APP_UID /gunlukler

# .NET 8+ imajları root olmayan bir kullanıcı (app) ile gelir. Uygulamayı root
# olarak çalıştırmamak, konteyner içinde bir açık istismar edilse bile saldırının
# yetkisini sınırlar.
USER $APP_UID

# .NET 8+ konteynerlerinde varsayılan dinleme portu.
EXPOSE 8080

ENTRYPOINT ["dotnet", "RestoranPro.dll"]
