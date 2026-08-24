using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class AuditDeposu
    {
        private string baglantiMetni;

        public AuditDeposu(RestoranAPI.Altyapi.VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        public void Ekle(AuditKayit kayit)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"INSERT INTO AuditLog
                    (KullaniciAdi, Rol, Islem, Varlik, KayitNo, Detay)
                    VALUES (@kullaniciAdi, @rol, @islem, @varlik, @kayitNo, @detay)", baglanti);

                komut.Parameters.AddWithValue("@kullaniciAdi", (object)kayit.KullaniciAdi ?? DBNull.Value);
                komut.Parameters.AddWithValue("@rol", (object)kayit.Rol ?? DBNull.Value);
                komut.Parameters.AddWithValue("@islem", kayit.Islem);
                komut.Parameters.AddWithValue("@varlik", kayit.Varlik);
                komut.Parameters.AddWithValue("@kayitNo", (object)kayit.KayitNo ?? DBNull.Value);
                komut.Parameters.AddWithValue("@detay", (object)kayit.Detay ?? DBNull.Value);

                komut.ExecuteNonQuery();
            }
        }

        public List<AuditKayit> SonKayitlar(int adet)
        {
            var liste = new List<AuditKayit>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "SELECT TOP (@adet) LogId, Tarih, KullaniciAdi, Rol, Islem, Varlik, KayitNo, Detay FROM AuditLog ORDER BY Tarih DESC",
                    baglanti);
                komut.Parameters.AddWithValue("@adet", adet);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var kayit = new AuditKayit();
                    kayit.LogId = okuyucu.GetInt32(0);
                    kayit.Tarih = okuyucu.GetDateTime(1);
                    kayit.KullaniciAdi = okuyucu.IsDBNull(2) ? null : okuyucu.GetString(2);
                    kayit.Rol = okuyucu.IsDBNull(3) ? null : okuyucu.GetString(3);
                    kayit.Islem = okuyucu.GetString(4);
                    kayit.Varlik = okuyucu.GetString(5);
                    kayit.KayitNo = okuyucu.IsDBNull(6) ? null : okuyucu.GetString(6);
                    kayit.Detay = okuyucu.IsDBNull(7) ? null : okuyucu.GetString(7);
                    liste.Add(kayit);
                }
            }

            return liste;
        }
        public (List<AuditKayit> Kayitlar, int ToplamAdet) SayfaliGetir(int sayfa, int sayfaBoyutu)
        {
            var liste = new List<AuditKayit>();
            int toplam = 0;

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var sayimKomut = new SqlCommand("SELECT COUNT(*) FROM AuditLog", baglanti);
                toplam = (int)sayimKomut.ExecuteScalar();

                var komut = new SqlCommand(@"
            SELECT LogId, Tarih, KullaniciAdi, Rol, Islem, Varlik, KayitNo, Detay
            FROM AuditLog
            ORDER BY Tarih DESC
            OFFSET @atlanacak ROWS
            FETCH NEXT @boyut ROWS ONLY", baglanti);

                komut.Parameters.AddWithValue("@atlanacak", (sayfa - 1) * sayfaBoyutu);
                komut.Parameters.AddWithValue("@boyut", sayfaBoyutu);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var kayit = new AuditKayit();
                    kayit.LogId = okuyucu.GetInt32(0);
                    kayit.Tarih = okuyucu.GetDateTime(1);
                    kayit.KullaniciAdi = okuyucu.IsDBNull(2) ? null : okuyucu.GetString(2);
                    kayit.Rol = okuyucu.IsDBNull(3) ? null : okuyucu.GetString(3);
                    kayit.Islem = okuyucu.GetString(4);
                    kayit.Varlik = okuyucu.GetString(5);
                    kayit.KayitNo = okuyucu.IsDBNull(6) ? null : okuyucu.GetString(6);
                    kayit.Detay = okuyucu.IsDBNull(7) ? null : okuyucu.GetString(7);
                    liste.Add(kayit);
                }
            }

            return (liste, toplam);
        }
    }
}