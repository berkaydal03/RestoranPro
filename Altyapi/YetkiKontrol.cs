using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using RestoranAPI.Depolar;
using RestoranAPI.Models;

namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// Rol bazli yetki denetimi.
    ///
    /// ONCEKI DAVRANIS: Denetim yalnizca oturumdaki "Rol" degerine bakiyordu.
    /// O deger ise girise yazilip bir daha hic dogrulanmiyordu. Sonuc:
    ///
    ///   - Isten cikarilan bir calisan pasife alindiginda, ACIK OTURUMU
    ///     zaman asimina (sekiz saat) kadar tum yetkileriyle calismaya devam
    ///     ediyordu. Pasife alma islemi, yoneticinin sandigi anda degil ancak
    ///     ertesi gun etkili oluyordu.
    ///   - Rolu dusurulen bir kullanici, oturumu boyunca eski rolunu
    ///     kullanmaya devam ediyordu.
    ///
    /// SIMDI: Kullanicinin varligi, etkinligi ve rolu her istekte veritabanindan
    /// okunur. Bu, istek basina Kullanicilar tablosuna birincil anahtar uzerinden
    /// tek bir okuma demektir; yetki kararinin guncel olmasi bu maliyete deger.
    /// Hesap pasife alinmis ya da silinmisse oturum aninda temizlenir.
    /// </summary>
    public class YetkiKontrol : ActionFilterAttribute
    {
        private string[] izinliRoller;

        public YetkiKontrol(params string[] roller)
        {
            izinliRoller = roller;
        }

        public override void OnActionExecuting(ActionExecutingContext baglam)
        {
            var oturum = baglam.HttpContext.Session;
            string? kullaniciAdi = oturum.GetString("KullaniciAdi");

            if (string.IsNullOrWhiteSpace(kullaniciAdi))
            {
                baglam.Result = new UnauthorizedObjectResult("Oturum açmanız gerekiyor.");
                return;
            }

            var kullaniciDeposu = baglam.HttpContext.RequestServices
                .GetRequiredService<KullaniciDeposu>();

            Kullanici kullanici = kullaniciDeposu.AdlaBul(kullaniciAdi);

            if (kullanici == null || !kullanici.Aktiflik)
            {
                // Oturum burada temizlenir: aksi halde kullanici her istekte
                // yeniden reddedilir ama cerezi elinde kalirdi.
                oturum.Clear();

                baglam.Result = new UnauthorizedObjectResult(
                    "Hesabınız artık etkin değil. Lütfen yeniden giriş yapın.");

                return;
            }

            string rol = kullanici.Rol.ToString();

            // Arayuz menuyu oturumdaki role gore uretiyor; veritabanindan gelen
            // deger farkliysa oturumdaki kopya guncellenir.
            if (oturum.GetString("Rol") != rol)
            {
                oturum.SetString("Rol", rol);
            }

            if (izinliRoller.Length > 0 && !izinliRoller.Contains(rol))
            {
                baglam.Result = new ObjectResult("Bu işlem için yetkiniz bulunmuyor.")
                {
                    StatusCode = 403
                };

                return;
            }

            base.OnActionExecuting(baglam);
        }
    }
}
