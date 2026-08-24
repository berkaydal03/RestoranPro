using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Data.SqlClient;

namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// DataProtection anahtarlarini veritabaninda saklar.
    ///
    /// ASP.NET Core oturum cerezlerini bu anahtarlarla sifreler. Varsayilan
    /// davranis anahtarlari dosya sistemine yazmaktir; konteynerde bu, konteyner
    /// her yeniden yaratildiginda anahtarlarin yok olmasi demektir. Sonuc: her
    /// guncellemede tum kullanicilar oturumdan duser.
    ///
    /// Anahtarlar veritabaninda tutulunca uygulama tamamen durumsuz hale gelir.
    /// Ayrica veritabani yedegi tek basina her seyi kapsar; ayrica anahtar
    /// yedeklemeye gerek kalmaz.
    ///
    /// NOT: Anahtarlar burada SIFRELENMEDEN durur. Veritabanina erisebilen biri
    /// zaten tum is verisine de erisebildigi icin bu, mevcut tehdit modelinde
    /// yeni bir acik yaratmaz.
    /// </summary>
    public class SqlXmlDeposu : IXmlRepository
    {
        private readonly string baglantiMetni;

        public SqlXmlDeposu(VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        public IReadOnlyCollection<XElement> GetAllElements()
        {
            var ogeler = new List<XElement>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "SELECT XmlIcerik FROM SifrelemeAnahtarlari ORDER BY AnahtarId", baglanti);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    ogeler.Add(XElement.Parse(okuyucu.GetString(0)));
                }
            }

            return ogeler;
        }

        public void StoreElement(XElement oge, string ad)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "INSERT INTO SifrelemeAnahtarlari (Ad, XmlIcerik) VALUES (@ad, @xml)", baglanti);

                komut.Parameters.AddWithValue("@ad", (object?)ad ?? DBNull.Value);
                komut.Parameters.AddWithValue("@xml", oge.ToString(SaveOptions.DisableFormatting));

                komut.ExecuteNonQuery();
            }
        }
    }
}
