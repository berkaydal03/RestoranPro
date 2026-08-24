namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// Veritabani baglanti bilgisini tek noktada toplar ve acilista dogrular.
    ///
    /// Daha once 11 ayri depo sinifi IConfiguration'i kendi icinde okuyordu.
    /// Baglanti tanimsizsa hicbiri sikayet etmiyor, hata ancak ilk SQL cagrisinda
    /// ve anlasilmaz bir bicimde ortaya cikiyordu. Burada tek yerde dogrulanir ve
    /// eksikse uygulama hic acilmaz.
    ///
    /// Depolar artik IConfiguration'a degil bu tipe bagimlidir; yani "yapilandirma
    /// sisteminin tamamina" degil, gercekten ihtiyac duyduklari tek degere.
    /// </summary>
    public class VeritabaniAyarlari
    {
        public string BaglantiMetni { get; }

        public VeritabaniAyarlari(IConfiguration yapilandirma)
        {
            string? metin = yapilandirma.GetConnectionString("RestoranDB");

            if (string.IsNullOrWhiteSpace(metin))
            {
                throw new InvalidOperationException(
                    "Veritabani baglanti metni tanimli degil.\n\n" +
                    "Asagidakilerden biriyle tanimlayin:\n" +
                    "  1) Ortam degiskeni (uretim / konteyner icin onerilen):\n" +
                    "     ConnectionStrings__RestoranDB=\"Server=...;Database=...;User Id=...;Password=...;\"\n" +
                    "  2) Gelistirme makinesinde appsettings.Development.json icinde\n" +
                    "     ConnectionStrings:RestoranDB anahtari\n" +
                    "     (ornek icin appsettings.Development.ornek.json dosyasina bakin)");
            }

            BaglantiMetni = metin;
        }
    }
}
