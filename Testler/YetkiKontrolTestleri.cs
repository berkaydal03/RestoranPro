using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RestoranAPI.Altyapi;
using RestoranAPI.Depolar;
using RestoranAPI.Models;

namespace Testler;

/// <summary>
/// Rol bazli yetki denetimi.
///
/// Bu suzgec sistemdeki tek yetki siniri; buradaki bir gevseme hicbir hata
/// mesaji uretmeden yetkisiz erisime donusur. En onemli senaryo isten cikarma:
/// pasife alinan bir kullanicinin ACIK oturumu aninda gecersiz olmali, sekiz
/// saatlik oturum zaman asimini beklememelidir.
/// </summary>
public class YetkiKontrolTestleri : IClassFixture<VeritabaniOrtami>
{
    private readonly VeritabaniOrtami ortam;
    private readonly KullaniciDeposu kullanicilar;

    public YetkiKontrolTestleri(VeritabaniOrtami gelenOrtam)
    {
        ortam = gelenOrtam;

        Skip.IfNot(ortam.Kullanilabilir, ortam.AtlamaSebebi ?? "");

        kullanicilar = new KullaniciDeposu(ortam.Ayarlar);
    }

    /// <summary>Her test kendi kullanicisini olusturur; testler birbirine bagli olmaz.</summary>
    private string KullaniciOlustur(string ek, Rol rol, bool aktif = true)
    {
        string ad = "yk_" + ek + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);

        kullanicilar.Ekle(new Kullanici
        {
            KullaniciAdi = ad,
            SifreHash = SifreAraci.Hashle("GecerliSifre!2026"),
            AdSoyad = "Test Kullanici",
            Rol = rol,
            Aktiflik = aktif
        });

        return ad;
    }

    private ActionExecutingContext BaglamKur(string? oturumdakiAd, string? oturumdakiRol)
    {
        var hizmetler = new ServiceCollection();
        hizmetler.AddSingleton(ortam.Ayarlar);
        hizmetler.AddSingleton<KullaniciDeposu>();

        var httpBaglam = new DefaultHttpContext
        {
            RequestServices = hizmetler.BuildServiceProvider()
        };

        var oturum = new SahteOturum();

        if (oturumdakiAd != null)
        {
            oturum.SetString("KullaniciAdi", oturumdakiAd);
        }

        if (oturumdakiRol != null)
        {
            oturum.SetString("Rol", oturumdakiRol);
        }

        httpBaglam.Session = oturum;

        var eylemBaglami = new ActionContext(
            httpBaglam, new RouteData(), new ActionDescriptor());

        return new ActionExecutingContext(
            eylemBaglami,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller: new object());
    }

    private static int? DurumKodu(ActionExecutingContext baglam)
    {
        if (baglam.Result is ObjectResult nesne)
        {
            return nesne.StatusCode;
        }

        return null;
    }

    [SkippableFact]
    public void Oturum_yoksa_401_doner()
    {
        var baglam = BaglamKur(null, null);

        new YetkiKontrol("Admin").OnActionExecuting(baglam);

        Assert.Equal(401, DurumKodu(baglam));
    }

    [SkippableFact]
    public void Pasife_alinan_kullanicinin_acik_oturumu_aninda_gecersizlesir()
    {
        string ad = KullaniciOlustur("pasif", Rol.Admin);

        // Kullanici giris yapmis; oturumunda Admin rolu yaziyor.
        var baglam = BaglamKur(ad, "Admin");

        // Bu sirada yonetici hesabi pasife aliyor.
        kullanicilar.DurumDegistir(ad, false);

        new YetkiKontrol("Admin").OnActionExecuting(baglam);

        Assert.Equal(401, DurumKodu(baglam));
    }

    [SkippableFact]
    public void Pasife_alinan_kullanicinin_oturumu_temizlenir()
    {
        string ad = KullaniciOlustur("temizle", Rol.Admin);
        var baglam = BaglamKur(ad, "Admin");

        kullanicilar.DurumDegistir(ad, false);

        new YetkiKontrol("Admin").OnActionExecuting(baglam);

        Assert.Null(baglam.HttpContext.Session.GetString("KullaniciAdi"));
    }

    [SkippableFact]
    public void Silinmis_kullanicinin_oturumu_gecersizdir()
    {
        var baglam = BaglamKur("hic_var_olmayan_kullanici", "Admin");

        new YetkiKontrol("Admin").OnActionExecuting(baglam);

        Assert.Equal(401, DurumKodu(baglam));
    }

    [SkippableFact]
    public void Oturumdaki_rol_veritabanindakinden_yuksekse_dikkate_alinmaz()
    {
        // Kullanici gercekte Kasiyer; oturumunda Admin yaziyor. Rol daha once
        // oturumdan okundugu icin bu senaryo dogrudan yetki yukseltmesiydi.
        string ad = KullaniciOlustur("rol", Rol.Kasiyer);
        var baglam = BaglamKur(ad, "Admin");

        new YetkiKontrol("Admin").OnActionExecuting(baglam);

        Assert.Equal(403, DurumKodu(baglam));
    }

    [SkippableFact]
    public void Oturumdaki_eskimis_rol_veritabanindakiyle_tazelenir()
    {
        string ad = KullaniciOlustur("tazele", Rol.Kasiyer);
        var baglam = BaglamKur(ad, "Admin");

        new YetkiKontrol("Kasiyer").OnActionExecuting(baglam);

        Assert.Equal("Kasiyer", baglam.HttpContext.Session.GetString("Rol"));
    }

    [SkippableFact]
    public void Yetkili_kullanici_gecer()
    {
        string ad = KullaniciOlustur("gecer", Rol.Admin);
        var baglam = BaglamKur(ad, "Admin");

        new YetkiKontrol("Admin", "Muhasebe").OnActionExecuting(baglam);

        Assert.Null(baglam.Result);
    }

    [SkippableFact]
    public void Rol_belirtilmemisse_oturum_acmis_herkes_gecer()
    {
        string ad = KullaniciOlustur("herkes", Rol.IK);
        var baglam = BaglamKur(ad, "IK");

        new YetkiKontrol().OnActionExecuting(baglam);

        Assert.Null(baglam.Result);
    }

    [SkippableFact]
    public void Yetkisiz_rol_403_alir()
    {
        string ad = KullaniciOlustur("yetkisiz", Rol.Kasiyer);
        var baglam = BaglamKur(ad, "Kasiyer");

        new YetkiKontrol("Admin").OnActionExecuting(baglam);

        Assert.Equal(403, DurumKodu(baglam));
    }

    /// <summary>
    /// Bellekte tutulan basit bir oturum. Gercek oturum SQL Server'da durur;
    /// bu testlerin sinadigi sey oturumun nerede saklandigi degil, suzgecin
    /// oturumdaki degerlerle ne yaptigi.
    /// </summary>
    private sealed class SahteOturum : ISession
    {
        private readonly Dictionary<string, byte[]> veri = new();

        public bool IsAvailable => true;
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public IEnumerable<string> Keys => veri.Keys;

        public void Clear() => veri.Clear();
        public void Remove(string key) => veri.Remove(key);
        public void Set(string key, byte[] value) => veri[key] = value;

        public bool TryGetValue(string key, out byte[] value)
        {
            return veri.TryGetValue(key, out value!);
        }

        public Task CommitAsync(CancellationToken t = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken t = default) => Task.CompletedTask;
    }
}
