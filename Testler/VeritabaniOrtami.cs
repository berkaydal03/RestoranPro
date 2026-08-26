using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RestoranAPI.Altyapi;

namespace Testler;

/// <summary>
/// Entegrasyon testleri icin gecici bir veritabani kurar.
///
/// Para hesaplari (adisyon toplami, stok dusumu, odeme) dogrudan SQL icinde
/// yapiliyor; bunlari sahte nesnelerle test etmek gercek davranisi olcmez.
/// Bu yuzden testler gercek bir SQL Server'a karsi calisir.
///
/// Her calistirmada benzersiz adli bir veritabani olusturulur, uzerinde
/// uygulamanin kendi goc betikleri calistirilir (yani sema uretimdekiyle ayni
/// yoldan kurulur) ve testler bitince veritabani silinir.
///
/// Baglanti adresi TEST_BAGLANTI ortam degiskeninden okunur; verilmezse yerel
/// SQLEXPRESS kullanilir.
/// </summary>
public class VeritabaniOrtami : IDisposable
{
    public VeritabaniAyarlari Ayarlar { get; }

    private readonly string veritabaniAdi;
    private readonly string sunucuBaglantisi;

    public bool Kullanilabilir { get; }
    public string? AtlamaSebebi { get; }

    public VeritabaniOrtami()
    {
        veritabaniAdi = "RestoranTest_" + Guid.NewGuid().ToString("N")[..12];

        string sablon = Environment.GetEnvironmentVariable("TEST_BAGLANTI")
            ?? @"Server=.\SQLEXPRESS;Trusted_Connection=True;TrustServerCertificate=True;";

        var kurucu = new SqlConnectionStringBuilder(sablon)
        {
            InitialCatalog = veritabaniAdi,
            ConnectTimeout = 5
        };

        sunucuBaglantisi = new SqlConnectionStringBuilder(sablon)
        {
            InitialCatalog = "master",
            ConnectTimeout = 5
        }.ConnectionString;

        Ayarlar = new VeritabaniAyarlari(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:RestoranDB"] = kurucu.ConnectionString
                })
                .Build());

        try
        {
            // Uygulamanin kendi goc yolu kullanilir: sema testlerde de
            // uretimdekiyle ayni bicimde kurulur.
            VeritabaniGocu.Uygula(Ayarlar.BaglantiMetni, NullLogger.Instance);
            Kullanilabilir = true;
        }
        catch (Exception hata)
        {
            // Gelistirme makinesinde SQL Server kurulu olmayabilir; testleri
            // cokertmek yerine atlamak dogru davranis.
            //
            // SUREKLI ENTEGRASYONDA DEGIL. Orada veritabani servisi ayaga
            // kalkmiyorsa bu bir sebep degil BULGUdur: sessizce atlanirsa
            // butun para yolu testleri kosmadigi halde boru hatti yesil
            // kalir ve kimse fark etmez. O yuzden CI'da hata firlatilir.
            if (SurekliEntegrasyondaMi())
            {
                throw new InvalidOperationException(
                    "SQL Server'a ulasilamadi ve CI ortamindayiz. Veritabani " +
                    "gerektiren testler burada ATLANAMAZ; atlansaydi bos bir " +
                    "yesil sonuc uretilirdi. Ayrinti: " + hata.Message, hata);
            }

            Kullanilabilir = false;
            AtlamaSebebi = "SQL Server'a ulasilamadi: " + hata.Message;
        }
    }

    /// <summary>
    /// GitHub Actions ve yaygin CI araclari CI=true tanimlar. Yerelde de
    /// zorlamak icin ayni degisken elle verilebilir.
    /// </summary>
    private static bool SurekliEntegrasyondaMi()
    {
        string? deger = Environment.GetEnvironmentVariable("CI");

        return !string.IsNullOrWhiteSpace(deger)
            && !deger.Equals("false", StringComparison.OrdinalIgnoreCase)
            && !deger.Equals("0", StringComparison.Ordinal);
    }

    /// <summary>Test verisi hazirlamak icin dogrudan SQL calistirir.</summary>
    public void Calistir(string sorgu)
    {
        using var baglanti = new SqlConnection(Ayarlar.BaglantiMetni);
        baglanti.Open();

        // QUOTED_IDENTIFIER acik olmali: tetikleyicili tablolarda yazma
        // islemleri aksi halde reddedilir.
        using var komut = new SqlCommand("SET QUOTED_IDENTIFIER ON; " + sorgu, baglanti);
        komut.ExecuteNonQuery();
    }

    public T Oku<T>(string sorgu)
    {
        using var baglanti = new SqlConnection(Ayarlar.BaglantiMetni);
        baglanti.Open();

        using var komut = new SqlCommand(sorgu, baglanti);
        return (T)Convert.ChangeType(komut.ExecuteScalar()!, typeof(T));
    }

    public void Dispose()
    {
        if (!Kullanilabilir)
        {
            return;
        }

        try
        {
            using var baglanti = new SqlConnection(sunucuBaglantisi);
            baglanti.Open();

            using var komut = new SqlCommand(
                $"ALTER DATABASE [{veritabaniAdi}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                $"DROP DATABASE [{veritabaniAdi}];", baglanti);

            komut.ExecuteNonQuery();
        }
        catch
        {
            // Temizlik basarisiz olursa testleri dusurmenin anlami yok;
            // geride kalan test veritabani zararsizdir.
        }

        GC.SuppressFinalize(this);
    }
}
