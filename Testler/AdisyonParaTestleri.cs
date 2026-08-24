using RestoranAPI.Depolar;
using RestoranAPI.Models;

namespace Testler;

/// <summary>
/// Adisyonun para yollari: toplam hesabi, odeme ve stok dusumu.
///
/// Bu hesaplar dogrudan SQL icinde yapiliyor, o yuzden gercek veritabanina
/// karsi test ediliyorlar. Buradaki bir hata ya musteriden yanlis para
/// alinmasina ya da stogun gercekle tutmamasina yol acar; ikisi de ancak
/// aylar sonra ve sayimda fark edilir.
/// </summary>
public class AdisyonParaTestleri : IClassFixture<VeritabaniOrtami>
{
    private readonly VeritabaniOrtami ortam;
    private readonly AdisyonDeposu adisyonlar;
    private readonly StokDeposu stoklar;

    public AdisyonParaTestleri(VeritabaniOrtami gelenOrtam)
    {
        ortam = gelenOrtam;

        Skip.IfNot(ortam.Kullanilabilir, ortam.AtlamaSebebi ?? "");

        adisyonlar = new AdisyonDeposu(ortam.Ayarlar);
        stoklar = new StokDeposu(ortam.Ayarlar);
    }

    /// <summary>
    /// Her test kendi masasini, urununu ve menu kalemini olusturur; boylece
    /// testler birbirinin verisine bagli olmaz.
    /// </summary>
    private (string MasaNo, string MenuKodu, string UrunKodu) Hazirla(
        string ek, decimal fiyat, decimal stokMiktari, decimal receteMiktari)
    {
        string masaNo = "M-" + ek;
        string menuKodu = "MN-" + ek;
        string urunKodu = "U-" + ek;

        ortam.Calistir($@"
            INSERT INTO Masalar (MasaNo, Kapasite, Bolum, Aktiflik)
            VALUES ('{masaNo}', 4, 0, 1);

            INSERT INTO Urunler (UrunKodu, UrunAdi, Kategori, Birim, MevcutMiktar,
                                 KritikSeviye, BirimFiyat, Aktiflik)
            VALUES ('{urunKodu}', 'Test Urun {ek}', 0, 0, {stokMiktari.ToString(System.Globalization.CultureInfo.InvariantCulture)},
                    1, 10, 1);

            INSERT INTO MenuUrunleri (MenuKodu, Ad, Kategori, SatisFiyati, HazirlamaSuresi, Aktiflik)
            VALUES ('{menuKodu}', 'Test Menu {ek}', 1,
                    {fiyat.ToString(System.Globalization.CultureInfo.InvariantCulture)}, 5, 1);

            INSERT INTO Receteler (MenuUrunId, UrunId, Miktar)
            SELECT m.MenuUrunId, u.UrunId,
                   {receteMiktari.ToString(System.Globalization.CultureInfo.InvariantCulture)}
            FROM MenuUrunleri m, Urunler u
            WHERE m.MenuKodu = '{menuKodu}' AND u.UrunKodu = '{urunKodu}';");

        return (masaNo, menuKodu, urunKodu);
    }

    [SkippableFact]
    public void Kalem_eklendikce_toplam_dogru_birikir()
    {
        var (masaNo, menuKodu, _) = Hazirla("T01", fiyat: 90m, stokMiktari: 100m, receteMiktari: 0.15m);

        string adisyonNo = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");

        var birinci = adisyonlar.KalemEkle(adisyonNo, menuKodu, 2, "", "testci");
        Assert.Equal(180m, birinci.ToplamTutar);

        var ikinci = adisyonlar.KalemEkle(adisyonNo, menuKodu, 1, "", "testci");
        Assert.Equal(270m, ikinci.ToplamTutar);

        Assert.Equal(270m, adisyonlar.NumaraylaBul(adisyonNo).ToplamTutar);
    }

    [SkippableFact]
    public void Kalem_eklenince_recete_kadar_stok_duser()
    {
        // 3 porsiyon x 0,25 kg = 0,75 kg dusmeli.
        var (masaNo, menuKodu, urunKodu) = Hazirla("T02", fiyat: 50m, stokMiktari: 10m, receteMiktari: 0.25m);

        decimal once = stoklar.KodlaBul(urunKodu).MevcutMiktar;

        string adisyonNo = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");
        adisyonlar.KalemEkle(adisyonNo, menuKodu, 3, "", "testci");

        decimal sonra = stoklar.KodlaBul(urunKodu).MevcutMiktar;

        Assert.Equal(once - 0.75m, sonra);
    }

    [SkippableFact]
    public void Kalem_iptal_edilince_stok_geri_yuklenir()
    {
        var (masaNo, menuKodu, urunKodu) = Hazirla("T03", fiyat: 50m, stokMiktari: 10m, receteMiktari: 0.5m);

        decimal baslangic = stoklar.KodlaBul(urunKodu).MevcutMiktar;

        string adisyonNo = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");
        var kalem = adisyonlar.KalemEkle(adisyonNo, menuKodu, 2, "", "testci");

        Assert.Equal(baslangic - 1m, stoklar.KodlaBul(urunKodu).MevcutMiktar);

        adisyonlar.KalemIptal(kalem.KalemId, "testci");

        // Stok basa donmeli; donmezse iptal edilen siparisler stogu sizdirir.
        Assert.Equal(baslangic, stoklar.KodlaBul(urunKodu).MevcutMiktar);
    }

    [SkippableFact]
    public void Iptal_edilen_kalem_toplamdan_dusulur()
    {
        var (masaNo, menuKodu, _) = Hazirla("T04", fiyat: 100m, stokMiktari: 100m, receteMiktari: 0.1m);

        string adisyonNo = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");

        adisyonlar.KalemEkle(adisyonNo, menuKodu, 1, "", "testci");
        var ikinci = adisyonlar.KalemEkle(adisyonNo, menuKodu, 2, "", "testci");

        Assert.Equal(300m, ikinci.ToplamTutar);

        decimal kalanToplam = adisyonlar.KalemIptal(ikinci.KalemId, "testci");

        Assert.Equal(100m, kalanToplam);
        Assert.Equal(100m, adisyonlar.NumaraylaBul(adisyonNo).ToplamTutar);
    }

    [SkippableFact]
    public void Kismi_odeme_kalani_dogru_hesaplar()
    {
        var (masaNo, menuKodu, _) = Hazirla("T05", fiyat: 60m, stokMiktari: 100m, receteMiktari: 0.1m);

        string adisyonNo = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");
        adisyonlar.KalemEkle(adisyonNo, menuKodu, 3, "", "testci");   // 180

        var ilk = adisyonlar.OdemeAl(adisyonNo, 100m, OdemeTipi.Nakit, "testci");

        Assert.Equal(100m, ilk.OdenenToplam);
        Assert.Equal(80m, ilk.Kalan);
        Assert.False(ilk.TamamlandiMi);

        var son = adisyonlar.OdemeAl(adisyonNo, 80m, OdemeTipi.KrediKarti, "testci");

        Assert.Equal(180m, son.OdenenToplam);
        Assert.Equal(0m, son.Kalan);
        Assert.True(son.TamamlandiMi);
    }

    [SkippableFact]
    public void Kalandan_fazla_odeme_reddedilir()
    {
        // Fazla tahsilat, kasa ile sistem arasinda aciga yol acar.
        var (masaNo, menuKodu, _) = Hazirla("T06", fiyat: 40m, stokMiktari: 100m, receteMiktari: 0.1m);

        string adisyonNo = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");
        adisyonlar.KalemEkle(adisyonNo, menuKodu, 1, "", "testci");   // 40

        var hata = Assert.Throws<InvalidOperationException>(
            () => adisyonlar.OdemeAl(adisyonNo, 50m, OdemeTipi.Nakit, "testci"));

        Assert.Contains("fazla olamaz", hata.Message);

        // Reddedilen odeme kayda gecmemeli.
        Assert.Empty(adisyonlar.OdemeleriGetir(adisyonNo));
    }

    [SkippableFact]
    public void Odenmemis_adisyon_kapatilamaz()
    {
        var (masaNo, menuKodu, _) = Hazirla("T07", fiyat: 75m, stokMiktari: 100m, receteMiktari: 0.1m);

        string adisyonNo = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");
        adisyonlar.KalemEkle(adisyonNo, menuKodu, 1, "", "testci");

        var hata = Assert.Throws<InvalidOperationException>(
            () => adisyonlar.AdisyonKapat(adisyonNo, "testci"));

        Assert.Contains("Ödenmemiş", hata.Message);
    }

    [SkippableFact]
    public void Ayni_masaya_ikinci_adisyon_acilamaz()
    {
        var (masaNo, _, _) = Hazirla("T08", fiyat: 10m, stokMiktari: 100m, receteMiktari: 0.1m);

        adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");

        var hata = Assert.Throws<InvalidOperationException>(
            () => adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci"));

        Assert.Contains("zaten açık", hata.Message);
    }

    [SkippableFact]
    public void Kapasiteden_fazla_kisi_icin_adisyon_acilamaz()
    {
        var (masaNo, _, _) = Hazirla("T09", fiyat: 10m, stokMiktari: 100m, receteMiktari: 0.1m);

        // Masa 4 kisilik.
        var hata = Assert.Throws<InvalidOperationException>(
            () => adisyonlar.AdisyonAc(masaNo, null!, 6, "test", "testci"));

        Assert.Contains("birleştirmeniz", hata.Message);
    }

    [SkippableFact]
    public void Odeme_tamamlanan_adisyon_kapatilabilir_ve_masa_bosalir()
    {
        var (masaNo, menuKodu, _) = Hazirla("T10", fiyat: 120m, stokMiktari: 100m, receteMiktari: 0.1m);

        string adisyonNo = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");
        adisyonlar.KalemEkle(adisyonNo, menuKodu, 1, "", "testci");
        adisyonlar.OdemeAl(adisyonNo, 120m, OdemeTipi.Nakit, "testci");

        adisyonlar.AdisyonKapat(adisyonNo, "testci");

        Assert.Null(adisyonlar.MasadakiAcikAdisyon(masaNo));

        // Masa bosaldigi icin yeni adisyon acilabilmeli.
        string yeni = adisyonlar.AdisyonAc(masaNo, null!, 2, "test", "testci");
        Assert.NotEqual(adisyonNo, yeni);
    }
}
