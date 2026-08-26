using RestoranAPI.Altyapi;

namespace Testler;

/// <summary>
/// Menu ice aktarim modulunun adres denetimi.
///
/// Bu denetim olmadan uc, "sunucuya istedigim yere istek attirma" araci olur:
/// tarayici sunucunun icinde calistigi icin ic servisler, bulut kimlik bilgisi
/// ucu ve yerel dosyalar erisilebilir hale gelir. Buradaki bir gevseme
/// disaridan fark edilmez, o yuzden sinirlar acikca sinaniyor.
///
/// Testler ag baglantisi gerektirmez: gecerli sayilan adresler de alan adi
/// yerine IP sabitiyle yazildi, boylece ad cozumlemesine ihtiyac kalmiyor.
/// </summary>
public class DisAdresDogrulayiciTestleri
{
    [Theory]
    // Yerel makine
    [InlineData("http://localhost/menu")]
    [InlineData("http://127.0.0.1/menu")]
    [InlineData("http://127.0.0.1:8080/api/giris")]
    [InlineData("http://[::1]/menu")]
    // Ozel aglar - compose agindaki diger servisler buralarda
    [InlineData("http://10.0.0.5/")]
    [InlineData("http://172.16.4.9/")]
    [InlineData("http://172.31.255.254/")]
    [InlineData("http://192.168.1.5/")]
    // Bulut saglayicilarinin kimlik bilgisi ucu
    [InlineData("http://169.254.169.254/latest/meta-data/")]
    // IPv6'ya gomulu IPv4: IPv4 kurallari uygulanmazsa sizar
    [InlineData("http://[::ffff:10.0.0.1]/")]
    [InlineData("http://[::ffff:127.0.0.1]/")]
    // Benzersiz yerel IPv6
    [InlineData("http://[fd00::1]/")]
    // 0.0.0.0/8 - bazi yiginlarda yerel makineye gider
    [InlineData("http://0.0.0.0/")]
    public void Ic_ag_adresleri_reddedilir(string adres)
    {
        Assert.False(DisAdresDogrulayici.Gecerli(adres, out string hata));
        Assert.NotEqual("", hata);
    }

    [Theory]
    [InlineData("file:///etc/passwd")]
    [InlineData("file://C:/Windows/win.ini")]
    [InlineData("ftp://sunucu/menu")]
    [InlineData("data:text/html,<h1>merhaba</h1>")]
    public void Http_disi_semalar_reddedilir(string adres)
    {
        Assert.False(DisAdresDogrulayici.Gecerli(adres, out string hata));
        Assert.Contains("http", hata);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("menu.html")]
    [InlineData("bu bir adres degil")]
    public void Bos_ve_bicimsiz_adresler_reddedilir(string? adres)
    {
        Assert.False(DisAdresDogrulayici.Gecerli(adres, out _));
    }

    [Fact]
    public void Adreste_kimlik_bilgisi_varsa_reddedilir()
    {
        Assert.False(DisAdresDogrulayici.Gecerli(
            "http://kullanici:sifre@8.8.8.8/menu", out string hata));

        Assert.Contains("kimlik", hata);
    }

    [Theory]
    [InlineData("http://8.8.8.8/menu")]
    [InlineData("https://1.1.1.1/menu?kategori=izgara")]
    [InlineData("https://93.184.216.34/")]
    public void Genel_internet_adreslerine_izin_verilir(string adres)
    {
        Assert.True(DisAdresDogrulayici.Gecerli(adres, out string hata), hata);
    }

    [Fact]
    public void Gezinme_adimlarindan_biri_ic_agdaysa_tumu_reddedilir()
    {
        var adimlar = new[] { "https://8.8.8.8/giris", "http://192.168.1.5/panel" };

        Assert.False(DisAdresDogrulayici.TumuGecerli(
            "https://8.8.8.8/menu", adimlar, out string hata));

        Assert.Contains("Gezinme", hata);
    }

    [Fact]
    public void Gezinme_adimlarinin_hepsi_genelse_kabul_edilir()
    {
        var adimlar = new[] { "https://8.8.8.8/giris", "https://1.1.1.1/restoranlar" };

        Assert.True(DisAdresDogrulayici.TumuGecerli(
            "https://8.8.8.8/menu", adimlar, out string hata), hata);
    }

    [Fact]
    public void Gezinme_adimi_yoksa_yalnizca_hedef_denetlenir()
    {
        Assert.True(DisAdresDogrulayici.TumuGecerli("https://8.8.8.8/menu", null, out _));
        Assert.False(DisAdresDogrulayici.TumuGecerli("http://127.0.0.1/menu", null, out _));
    }
}
