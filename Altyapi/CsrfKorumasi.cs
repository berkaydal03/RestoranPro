using Microsoft.AspNetCore.Antiforgery;

namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// CSRF (siteler arasi istek sahteciligi) korumasi.
    ///
    /// Saldiri sekli: kullanici sistemde oturum acikken kotu niyetli bir sayfaya
    /// girer; o sayfa arka planda POST /api/adisyon/.../odeme gibi bir istek
    /// atar. Tarayici oturum cerezini otomatik ekledigi icin istek yetkili
    /// sayilir.
    ///
    /// Iki katmanli savunma:
    ///   1. Oturum cerezinde SameSite=Strict — cerez baska siteden gelen
    ///      isteklere hic eklenmez. Saldirilarin buyuk cogunlugunu keser.
    ///   2. Bu ara katman — sunucunun urettigi bir token'in BASLIKTA gelmesini
    ///      sart kosar. Baska bir kokendeki sayfa bu token'i okuyamaz (tarayici
    ///      koken politikasi engeller), dolayisiyla uretemez.
    ///
    /// Token istemciye JavaScript'in okuyabilecegi bir cerezle verilir; istemci
    /// onu X-CSRF-TOKEN basligina koyar (bkz. wwwroot/guvenlik.js).
    /// </summary>
    public class CsrfKorumasi
    {
        private const string OkunabilirCerez = "XSRF-TOKEN";

        private static readonly string[] GuvenliYontemler =
            { "GET", "HEAD", "OPTIONS", "TRACE" };

        private readonly RequestDelegate sonraki;
        private readonly IAntiforgery antiforgery;

        public CsrfKorumasi(RequestDelegate gelenSonraki, IAntiforgery gelenAntiforgery)
        {
            sonraki = gelenSonraki;
            antiforgery = gelenAntiforgery;
        }

        /// <summary>
        /// Kok ("/") ya da .html ile biten yollar sayfa istegi sayilir.
        /// </summary>
        private static bool SayfaIstegiMi(PathString yol)
        {
            string deger = yol.Value ?? "/";

            return deger == "/"
                || deger.EndsWith("/", StringComparison.Ordinal)
                || deger.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
        }

        public async Task InvokeAsync(HttpContext baglam)
        {
            string yontem = baglam.Request.Method;

            if (GuvenliYontemler.Contains(yontem, StringComparer.OrdinalIgnoreCase))
            {
                // Token yalnizca sayfa yuklenirken uretilir; her css/js/ikon
                // istegi icin cerez yazmanin anlami yok.
                if (!SayfaIstegiMi(baglam.Request.Path))
                {
                    await sonraki(baglam);
                    return;
                }

                var jetonlar = antiforgery.GetAndStoreTokens(baglam);

                if (jetonlar.RequestToken != null)
                {
                    baglam.Response.Cookies.Append(OkunabilirCerez, jetonlar.RequestToken,
                        new CookieOptions
                        {
                            // JavaScript okuyabilmeli: token'i baslikta gonderecek.
                            // Bu bir sir degil; sirri tasiyan diger cerez HttpOnly.
                            HttpOnly = false,
                            SameSite = SameSiteMode.Strict,
                            Secure = baglam.Request.IsHttps,
                            IsEssential = true,
                            Path = "/"
                        });
                }

                await sonraki(baglam);
                return;
            }

            try
            {
                await antiforgery.ValidateRequestAsync(baglam);
            }
            catch (AntiforgeryValidationException)
            {
                baglam.Response.StatusCode = StatusCodes.Status400BadRequest;
                baglam.Response.ContentType = "application/json; charset=utf-8";

                await baglam.Response.WriteAsync(
                    "{\"hata\":\"Güvenlik doğrulaması başarısız. Sayfayı yenileyip tekrar deneyin.\"}");

                return;
            }

            await sonraki(baglam);
        }
    }
}
