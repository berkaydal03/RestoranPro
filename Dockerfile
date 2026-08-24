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
RUN dotnet restore

# Kaynak kodun tamamı bu adımda gelir.
COPY . .
RUN dotnet publish -c Release -o /uygulama --no-restore


# -----------------------------------------------------------------------------
#  2. AŞAMA — ÇALIŞMA
# -----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS calisma
WORKDIR /uygulama

COPY --from=derleme /uygulama .

# .NET 8+ imajları root olmayan bir kullanıcı (app) ile gelir. Uygulamayı root
# olarak çalıştırmamak, konteyner içinde bir açık istismar edilse bile saldırının
# yetkisini sınırlar.
USER $APP_UID

# .NET 8+ konteynerlerinde varsayılan dinleme portu.
EXPOSE 8080

ENTRYPOINT ["dotnet", "RestoranPro.dll"]
