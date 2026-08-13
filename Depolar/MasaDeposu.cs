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
    }
}