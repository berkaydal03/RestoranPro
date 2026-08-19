using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class MasaDeposu
    {
        private string baglantiMetni;

        public MasaDeposu(IConfiguration config)
        {
            baglantiMetni = config.GetConnectionString("RestoranDB");
        }

        public List<Masa> TumunuGetir()
        {
            var masalar = new List<Masa>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("SELECT MasaNo, Kapasite, Bolum, Aktiflik FROM Masalar", baglanti);
                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var masa = new Masa();
                    masa.MasaNo = okuyucu.GetString(0);
                    masa.Kapasite = okuyucu.GetInt32(1);
                    masa.Mekan = (Bolum)okuyucu.GetInt32(2);
                    masa.Aktiflik = okuyucu.GetBoolean(3);
                    masalar.Add(masa);
                }
            }

            return masalar;
        }

        public Masa NumaraylaBul(string masaNo)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("SELECT MasaNo, Kapasite, Bolum, Aktiflik FROM Masalar WHERE MasaNo = @masaNo", baglanti);
                komut.Parameters.AddWithValue("@masaNo", masaNo);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    var masa = new Masa();
                    masa.MasaNo = okuyucu.GetString(0);
                    masa.Kapasite = okuyucu.GetInt32(1);
                    masa.Mekan = (Bolum)okuyucu.GetInt32(2);
                    masa.Aktiflik = okuyucu.GetBoolean(3);
                    return masa;
                }
            }

            return null;
        }

        public bool NumaraVarMi(string masaNo)
        {
            return NumaraylaBul(masaNo) != null;
        }

        public void Ekle(Masa masa)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("INSERT INTO Masalar (MasaNo, Kapasite, Bolum, Aktiflik) VALUES (@masaNo, @kapasite, @bolum, @aktiflik)", baglanti);
                komut.Parameters.AddWithValue("@masaNo", masa.MasaNo);
                komut.Parameters.AddWithValue("@kapasite", masa.Kapasite);
                komut.Parameters.AddWithValue("@bolum", (int)masa.Mekan);
                komut.Parameters.AddWithValue("@aktiflik", masa.Aktiflik);

                komut.ExecuteNonQuery();
            }
        }

        public void MasaGuncelle(Masa masa)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("UPDATE Masalar SET Kapasite = @kapasite, Bolum = @bolum, Aktiflik = @aktiflik WHERE MasaNo = @masaNo", baglanti);
                komut.Parameters.AddWithValue("@masaNo", masa.MasaNo);
                komut.Parameters.AddWithValue("@kapasite", masa.Kapasite);
                komut.Parameters.AddWithValue("@bolum", (int)masa.Mekan);
                komut.Parameters.AddWithValue("@aktiflik", masa.Aktiflik);

                komut.ExecuteNonQuery();
            }
        }
        public List<Masa> UygunMasalariGetir(int kisiSayisi, DateTime rezZamani, string haricRezNo)
        {
            var masalar = new List<Masa>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT m.MasaNo, m.Kapasite, m.Bolum, m.Aktiflik
            FROM Masalar m
            WHERE m.Aktiflik = 1
              AND m.Kapasite >= @kisiSayisi
              AND NOT EXISTS (
                    SELECT 1
                    FROM Rezervasyonlar r
                    WHERE r.MasaId = m.MasaId
                      AND r.RezDurum NOT IN (4, 5)
                      AND (@haricRezNo IS NULL OR r.RezNo <> @haricRezNo)
                      AND @rezZamani < DATEADD(HOUR, 2, r.RezZaman)
                      AND r.RezZaman < DATEADD(HOUR, 2, @rezZamani)
              )
            ORDER BY m.Kapasite", baglanti);

                komut.Parameters.AddWithValue("@kisiSayisi", kisiSayisi);
                komut.Parameters.AddWithValue("@rezZamani", rezZamani);
                komut.Parameters.AddWithValue("@haricRezNo", (object)haricRezNo ?? DBNull.Value);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var masa = new Masa();
                    masa.MasaNo = okuyucu.GetString(0);
                    masa.Kapasite = okuyucu.GetInt32(1);
                    masa.Mekan = (Bolum)okuyucu.GetInt32(2);
                    masa.Aktiflik = okuyucu.GetBoolean(3);
                    masalar.Add(masa);
                }
            }

            return masalar;
        }
        public List<Masa> UygunMasalariKilitleyerekGetir(SqlConnection baglanti, SqlTransaction islem, int kisiSayisi, DateTime rezZamani, string haricRezNo)
        {
            var masalar = new List<Masa>();

            var komut = new SqlCommand(@"
        SELECT m.MasaNo, m.Kapasite, m.Bolum, m.Aktiflik
        FROM Masalar m WITH (UPDLOCK, HOLDLOCK)
        WHERE m.Aktiflik = 1
          AND m.Kapasite >= @kisiSayisi
          AND NOT EXISTS (
                SELECT 1
                FROM Rezervasyonlar r WITH (UPDLOCK, HOLDLOCK)
                WHERE r.MasaId = m.MasaId
                  AND r.RezDurum NOT IN (4, 5)
                  AND (@haricRezNo IS NULL OR r.RezNo <> @haricRezNo)
                  AND @rezZamani < DATEADD(HOUR, 2, r.RezZaman)
                  AND r.RezZaman < DATEADD(HOUR, 2, @rezZamani)
          )
        ORDER BY m.Kapasite", baglanti, islem);

            komut.Parameters.AddWithValue("@kisiSayisi", kisiSayisi);
            komut.Parameters.AddWithValue("@rezZamani", rezZamani);
            komut.Parameters.AddWithValue("@haricRezNo", (object)haricRezNo ?? DBNull.Value);

            var okuyucu = komut.ExecuteReader();

            while (okuyucu.Read())
            {
                var masa = new Masa();
                masa.MasaNo = okuyucu.GetString(0);
                masa.Kapasite = okuyucu.GetInt32(1);
                masa.Mekan = (Bolum)okuyucu.GetInt32(2);
                masa.Aktiflik = okuyucu.GetBoolean(3);
                masalar.Add(masa);
            }

            okuyucu.Close();
            return masalar;
        }
        public List<DateTime> AlternatifSaatBul(int kisiSayisi, DateTime istenenZaman, int oneriAdedi)
        {
            var alternatifler = new List<DateTime>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            WITH Saatler AS (
                SELECT DATEADD(MINUTE, 30 * n, CAST(@gun AS DATETIME)) AS Dilim
                FROM (SELECT TOP (25) ROW_NUMBER() OVER (ORDER BY object_id) - 1 + 22 AS n
                      FROM sys.objects) AS Sayilar
            )
            SELECT TOP (@adet) s.Dilim
            FROM Saatler s
            WHERE s.Dilim <> @istenen
              AND s.Dilim > GETDATE()
              AND EXISTS (
                    SELECT 1 FROM Masalar m
                    WHERE m.Aktiflik = 1
                      AND m.Kapasite >= @kisiSayisi
                      AND NOT EXISTS (
                            SELECT 1 FROM Rezervasyonlar r
                            WHERE r.MasaId = m.MasaId
                              AND r.RezDurum NOT IN (4, 5)
                              AND s.Dilim < DATEADD(HOUR, 2, r.RezZaman)
                              AND r.RezZaman < DATEADD(HOUR, 2, s.Dilim)
                      )
              )
            ORDER BY ABS(DATEDIFF(MINUTE, s.Dilim, @istenen))", baglanti);

                komut.Parameters.AddWithValue("@gun", istenenZaman.Date);
                komut.Parameters.AddWithValue("@istenen", istenenZaman);
                komut.Parameters.AddWithValue("@kisiSayisi", kisiSayisi);
                komut.Parameters.AddWithValue("@adet", oneriAdedi);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    alternatifler.Add(okuyucu.GetDateTime(0));
                }
            }

            return alternatifler;
        }

        public void Guncelle()
        {
         
        }
        public bool GelecekRezervasyonuVarMi(string masaNo)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"SELECT COUNT(*)
            FROM Rezervasyonlar r
            INNER JOIN Masalar m ON r.MasaId = m.MasaId
            WHERE m.MasaNo = @masaNo
              AND r.RezZaman > GETDATE()
              AND r.RezDurum NOT IN (4, 5)", baglanti);

                komut.Parameters.AddWithValue("@masaNo", masaNo);

                return (int)komut.ExecuteScalar() > 0;
            }
        }
        public int AktifMasaSayisi()
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("SELECT COUNT(*) FROM Masalar WHERE Aktiflik = 1", baglanti);
                return (int)komut.ExecuteScalar();
            }
        }
    }
}