using RestoranAPI.Models;
using RestoranAPI.Servisler;

namespace Testler;

/// <summary>
/// Personel ihtiyaci hesabi. Bu sayilar vardiya planlamasina girdi oldugu icin
/// yanlis hesap ya fazla personel cagirtir (gereksiz maliyet) ya da eksik
/// personelle servise cikilmasina yol acar.
/// </summary>
public class PersonelHesaplamaTestleri
{
    private readonly PersonelHesaplamaBotu bot = new();

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]     // tek musteri icin bile bir garson gerekir
    [InlineData(20, 1)]    // tam sinir
    [InlineData(21, 2)]    // sinirin bir ustu yeni garson gerektirir
    [InlineData(40, 2)]
    [InlineData(41, 3)]
    public void Garson_sayisi_yukari_yuvarlanir(int musteri, int beklenen)
    {
        // Yukari yuvarlama onemli: 21 musteriye 1,05 garson atanamaz.
        Assert.Equal(beklenen, bot.GarsonSayisiHesapla(musteri));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    public void Komi_sayisi_garson_basina_hesaplanir(int garson, int beklenen)
    {
        Assert.Equal(beklenen, bot.KomiSayisiHesapla(garson));
    }

    [Fact]
    public void Iptal_edilen_rezervasyonlar_musteri_sayisina_katilmaz()
    {
        // Iptal edilmis rezervasyon icin personel cagirmak, dogrudan bosa
        // giden maliyet demektir.
        var baslangic = new DateTime(2026, 8, 25, 18, 0, 0);
        var bitis = new DateTime(2026, 8, 25, 23, 0, 0);

        var rezervasyonlar = new List<Rezervasyon>
        {
            new() { RezZaman = baslangic.AddHours(1), KisiSayisi = 4, RezDurum = Durum.Beklemede },
            new() { RezZaman = baslangic.AddHours(2), KisiSayisi = 6, RezDurum = Durum.IptalEdildi },
            new() { RezZaman = baslangic.AddHours(3), KisiSayisi = 2, RezDurum = Durum.Beklemede }
        };

        int musteri = bot.MusteriSayisiHesapla(rezervasyonlar, baslangic, bitis);

        Assert.Equal(6, musteri);
    }

    [Fact]
    public void Zaman_araligi_disindaki_rezervasyonlar_sayilmaz()
    {
        var baslangic = new DateTime(2026, 8, 25, 18, 0, 0);
        var bitis = new DateTime(2026, 8, 25, 20, 0, 0);

        var rezervasyonlar = new List<Rezervasyon>
        {
            new() { RezZaman = baslangic.AddHours(-1), KisiSayisi = 10, RezDurum = Durum.Beklemede },
            new() { RezZaman = baslangic.AddMinutes(30), KisiSayisi = 4, RezDurum = Durum.Beklemede },
            new() { RezZaman = bitis.AddHours(1), KisiSayisi = 8, RezDurum = Durum.Beklemede }
        };

        Assert.Equal(4, bot.MusteriSayisiHesapla(rezervasyonlar, baslangic, bitis));
        Assert.Equal(1, bot.KacRezervasyonVar(rezervasyonlar, baslangic, bitis));
    }

    [Fact]
    public void Bos_liste_sifir_doner()
    {
        var bos = new List<Rezervasyon>();

        Assert.Equal(0, bot.MusteriSayisiHesapla(bos, DateTime.Now, DateTime.Now.AddHours(4)));
        Assert.Equal(0, bot.KacRezervasyonVar(bos, DateTime.Now, DateTime.Now.AddHours(4)));
    }
}
