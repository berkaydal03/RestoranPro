using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class KullaniciDeposu
    {
        private string baglantiMetni;

        public KullaniciDeposu(RestoranAPI.Altyapi.VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        public Kullanici AdlaBul(string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "SELECT KullaniciId, KullaniciAdi, SifreHash, AdSoyad, Rol, Aktiflik FROM Kullanicilar WHERE KullaniciAdi = @ad",
                    baglanti);
                komut.Parameters.AddWithValue("@ad", kullaniciAdi);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    var kullanici = new Kullanici();
                    kullanici.KullaniciId = okuyucu.GetInt32(0);
                    kullanici.KullaniciAdi = okuyucu.GetString(1);
                    kullanici.SifreHash = okuyucu.GetString(2);
                    kullanici.AdSoyad = okuyucu.GetString(3);
                    kullanici.Rol = (Rol)okuyucu.GetInt32(4);
                    kullanici.Aktiflik = okuyucu.GetBoolean(5);
                    return kullanici;
                }
            }

            return null;
        }

        /// <summary>
        /// Sistemde hic kullanici olup olmadigini soyler. Yalnizca acilistaki
        /// ilk yonetici kurulumu icin kullanilir; tum kayitlari cekmeye gerek
        /// olmadigindan COUNT ile sinanir.
        /// </summary>
        public bool HicKullaniciVarMi()
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("SELECT COUNT(*) FROM Kullanicilar", baglanti);

                return (int)komut.ExecuteScalar() > 0;
            }
        }

        public void Ekle(Kullanici kullanici)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "INSERT INTO Kullanicilar (KullaniciAdi, SifreHash, AdSoyad, Rol, Aktiflik) VALUES (@ad, @hash, @adSoyad, @rol, @aktiflik)",
                    baglanti);

                komut.Parameters.AddWithValue("@ad", kullanici.KullaniciAdi);
                komut.Parameters.AddWithValue("@hash", kullanici.SifreHash);
                komut.Parameters.AddWithValue("@adSoyad", kullanici.AdSoyad);
                komut.Parameters.AddWithValue("@rol", (int)kullanici.Rol);
                komut.Parameters.AddWithValue("@aktiflik", kullanici.Aktiflik);

                komut.ExecuteNonQuery();
            }
        }
        public List<Kullanici> TumunuGetir()
        {
            var liste = new List<Kullanici>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "SELECT KullaniciId, KullaniciAdi, SifreHash, AdSoyad, Rol, Aktiflik FROM Kullanicilar ORDER BY KullaniciId",
                    baglanti);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var kullanici = new Kullanici();
                    kullanici.KullaniciId = okuyucu.GetInt32(0);
                    kullanici.KullaniciAdi = okuyucu.GetString(1);
                    kullanici.SifreHash = okuyucu.GetString(2);
                    kullanici.AdSoyad = okuyucu.GetString(3);
                    kullanici.Rol = (Rol)okuyucu.GetInt32(4);
                    kullanici.Aktiflik = okuyucu.GetBoolean(5);
                    liste.Add(kullanici);
                }
            }

            return liste;
        }

        /// <summary>
        /// Kullanicinin sifre ozetini gunceller. Sifre degistirme akisinin yani
        /// sira, eski bicimdeki ozetlerin basarili girisin ardindan sessizce
        /// yukseltilmesi icin de kullanilir.
        /// </summary>
        public void SifreOzetiGuncelle(string kullaniciAdi, string yeniOzet)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "UPDATE Kullanicilar SET SifreHash = @ozet WHERE KullaniciAdi = @ad", baglanti);

                komut.Parameters.AddWithValue("@ad", kullaniciAdi);
                komut.Parameters.AddWithValue("@ozet", yeniOzet);

                komut.ExecuteNonQuery();
            }
        }

        public void DurumDegistir(string kullaniciAdi, bool aktiflik)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("UPDATE Kullanicilar SET Aktiflik = @aktiflik WHERE KullaniciAdi = @ad", baglanti);
                komut.Parameters.AddWithValue("@ad", kullaniciAdi);
                komut.Parameters.AddWithValue("@aktiflik", aktiflik);

                komut.ExecuteNonQuery();
            }
        }
    }
}