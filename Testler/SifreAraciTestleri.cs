using System.Security.Cryptography;
using System.Text;
using RestoranAPI.Altyapi;

namespace Testler;

/// <summary>
/// Sifre ozetleme ve dogrulama testleri.
///
/// Burasi sistemin en kritik yeri: bir hata ya herkesin giris yapamamasina ya
/// da yanlis sifreyle giris yapilabilmesine yol acar. Ozellikle eski SHA-256
/// ozetlerinden PBKDF2'ye gecis yolu test edilmeli; o yol bozulursa mevcut
/// kullanicilar sisteme giremez ve bunu ancak musteri arayinca ogreniriz.
/// </summary>
public class SifreAraciTestleri
{
    [Fact]
    public void Hashlenen_sifre_dogrulanir()
    {
        string ozet = SifreAraci.Hashle("GucluSifre123!");

        Assert.True(SifreAraci.Dogrula("GucluSifre123!", ozet));
    }

    [Fact]
    public void Yanlis_sifre_reddedilir()
    {
        string ozet = SifreAraci.Hashle("GucluSifre123!");

        Assert.False(SifreAraci.Dogrula("GucluSifre123", ozet));
        Assert.False(SifreAraci.Dogrula("guclusifre123!", ozet));
        Assert.False(SifreAraci.Dogrula("", ozet));
    }

    [Fact]
    public void Ayni_sifre_her_seferinde_farkli_ozet_uretir()
    {
        // Tuz rastgele oldugu icin iki ozet birbirinden farkli olmali.
        // Ayni cikmasi, tuzun kullanilmadigi anlamina gelirdi: ayni sifreyi
        // kullanan iki kullanici ayni ozeti alir ve tek bir kirilma ikisini
        // birden acar.
        string birinci = SifreAraci.Hashle("AyniSifre!1");
        string ikinci = SifreAraci.Hashle("AyniSifre!1");

        Assert.NotEqual(birinci, ikinci);
        Assert.True(SifreAraci.Dogrula("AyniSifre!1", birinci));
        Assert.True(SifreAraci.Dogrula("AyniSifre!1", ikinci));
    }

    [Fact]
    public void Ozet_beklenen_bicimde_uretilir()
    {
        string ozet = SifreAraci.Hashle("Sifre!123");
        string[] parcalar = ozet.Split('$');

        Assert.Equal(4, parcalar.Length);
        Assert.Equal("pbkdf2", parcalar[0]);

        // Dongu sayisi ozetin icinde saklanir; ileride artirildiginda eski
        // ozetlerin dogrulanabilir kalmasi buna bagli.
        Assert.True(int.TryParse(parcalar[1], out int dongu));
        Assert.True(dongu >= 600_000, $"Dongu sayisi dusuk: {dongu}");
    }

    // ---------------------------------------------------------------------
    //  ESKI SHA-256 OZETLERINDEN GECIS
    // ---------------------------------------------------------------------

    /// <summary>
    /// Sistemin ilk surumunun urettigi bicimde ozet uretir: tuzsuz, tek gecis.
    /// </summary>
    private static string EskiBicimdeOzetle(string sifre)
    {
        byte[] baytlar = SHA256.HashData(Encoding.UTF8.GetBytes(sifre));
        return Convert.ToBase64String(baytlar);
    }

    [Fact]
    public void Eski_bicimdeki_ozet_hala_dogrulanir()
    {
        // Bu bozulursa mevcut butun kullanicilar sisteme giremez.
        string eskiOzet = EskiBicimdeOzetle("admin123");

        Assert.True(SifreAraci.Dogrula("admin123", eskiOzet));
    }

    [Fact]
    public void Eski_bicimde_yanlis_sifre_reddedilir()
    {
        string eskiOzet = EskiBicimdeOzetle("admin123");

        Assert.False(SifreAraci.Dogrula("admin124", eskiOzet));
    }

    [Fact]
    public void Eski_bicimdeki_ozet_yukseltilmeli_olarak_isaretlenir()
    {
        string eskiOzet = EskiBicimdeOzetle("admin123");

        Assert.True(SifreAraci.YukseltilmeliMi(eskiOzet));
    }

    [Fact]
    public void Yeni_bicimdeki_ozet_yukseltilmeye_calisilmaz()
    {
        // Aksi halde her giriste bosuna yeniden hashlenir ve veritabanina
        // gereksiz yazma yapilir.
        string yeniOzet = SifreAraci.Hashle("admin123");

        Assert.False(SifreAraci.YukseltilmeliMi(yeniOzet));
    }

    [Fact]
    public void Yukseltme_sonrasi_ayni_sifreyle_giris_surer()
    {
        // Gercek akisin ozeti: kullanici eski ozetle giris yapar, sistem
        // ozeti yukseltir, kullanici ayni sifreyle girmeye devam eder.
        string eskiOzet = EskiBicimdeOzetle("KullaniciSifresi1");

        Assert.True(SifreAraci.Dogrula("KullaniciSifresi1", eskiOzet));

        string yukseltilmis = SifreAraci.Hashle("KullaniciSifresi1");

        Assert.True(SifreAraci.Dogrula("KullaniciSifresi1", yukseltilmis));
        Assert.False(SifreAraci.YukseltilmeliMi(yukseltilmis));
    }

    // ---------------------------------------------------------------------
    //  BOZUK GIRDILER
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("pbkdf2$")]
    [InlineData("pbkdf2$600000$tuz")]
    [InlineData("pbkdf2$abc$tuz$ozet")]
    [InlineData("pbkdf2$600000$gecersiz!base64$ozet")]
    [InlineData("bu-gecerli-base64-degil!!!")]
    public void Bozuk_ozet_cokmeden_reddedilir(string bozukOzet)
    {
        // Veritabanindaki bir kayit bozulmus olabilir; bu durumda uygulama
        // hata firlatip 500 dondurmemeli, sadece girisi reddetmeli.
        bool sonuc = SifreAraci.Dogrula("herhangiBirSifre", bozukOzet);

        Assert.False(sonuc);
    }

    [Fact]
    public void Null_ozet_cokmeden_reddedilir()
    {
        Assert.False(SifreAraci.Dogrula("sifre", null!));
    }
}
