using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class PersonelDeposu
    {
        private string baglantiMetni;

        public PersonelDeposu(IConfiguration config)
        {
            baglantiMetni = config.GetConnectionString("RestoranDB");
        }

        public List<Eleman> TumunuGetir()
        {
            var personeller = new List<Eleman>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
    "SELECT PersonelNo, AdSoyad, Gorev, CalismaDurumu, UcretTipi, UcretTutari FROM Personeller",
    baglanti);
                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var personel = new Eleman();
                    personel.PersonelNo = okuyucu.GetString(0);
                    personel.AdSoyad = okuyucu.GetString(1);
                    personel.gorev = (Gorev)okuyucu.GetInt32(2);
                    personel.CalismaDurumu = okuyucu.GetBoolean(3);
                    personel.UcretTipi = (UcretTipi)okuyucu.GetInt32(4);
                    personel.UcretTutari = okuyucu.GetDecimal(5);
                    personeller.Add(personel);
                    
                }
            }

            return personeller;
        }

        public Eleman NumaraylaBul(string personelNo)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "SELECT PersonelNo, AdSoyad, Gorev, CalismaDurumu, UcretTipi, UcretTutari FROM Personeller WHERE PersonelNo = @personelNo",
                    baglanti);

                komut.Parameters.AddWithValue("@personelNo", personelNo);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    var personel = new Eleman();
                    personel.PersonelNo = okuyucu.GetString(0);
                    personel.AdSoyad = okuyucu.GetString(1);
                    personel.gorev = (Gorev)okuyucu.GetInt32(2);
                    personel.CalismaDurumu = okuyucu.GetBoolean(3);
                    personel.UcretTipi = (UcretTipi)okuyucu.GetInt32(4);
                    personel.UcretTutari = okuyucu.GetDecimal(5);
                    return personel;
                }
            }

            return null;
        }

        public bool PersonelVarMi(string personelNo)
        {
            return NumaraylaBul(personelNo) != null;
        }

        public void Ekle(Eleman personel)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
    "INSERT INTO Personeller (PersonelNo, AdSoyad, Gorev, CalismaDurumu, UcretTipi, UcretTutari) VALUES (@personelNo, @adSoyad, @gorev, @calismaDurumu, @ucretTipi, @ucretTutari)",
    baglanti);

                komut.Parameters.AddWithValue("@ucretTipi", (int)personel.UcretTipi);
                komut.Parameters.AddWithValue("@ucretTutari", personel.UcretTutari);
                komut.Parameters.AddWithValue("@personelNo", personel.PersonelNo);
                komut.Parameters.AddWithValue("@adSoyad", personel.AdSoyad);
                komut.Parameters.AddWithValue("@gorev", (int)personel.gorev);
                komut.Parameters.AddWithValue("@calismaDurumu", personel.CalismaDurumu);

                komut.ExecuteNonQuery();
            }
        }

        public void PersonelGuncelle(Eleman personel)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
    "UPDATE Personeller SET AdSoyad = @adSoyad, Gorev = @gorev, CalismaDurumu = @calismaDurumu, UcretTipi = @ucretTipi, UcretTutari = @ucretTutari WHERE PersonelNo = @personelNo",
    baglanti);

                komut.Parameters.AddWithValue("@personelNo", personel.PersonelNo);
                komut.Parameters.AddWithValue("@adSoyad", personel.AdSoyad);
                komut.Parameters.AddWithValue("@gorev", (int)personel.gorev);
                komut.Parameters.AddWithValue("@calismaDurumu", personel.CalismaDurumu);
                komut.Parameters.AddWithValue("@ucretTipi", (int)personel.UcretTipi);
                komut.Parameters.AddWithValue("@ucretTutari", personel.UcretTutari);

                komut.ExecuteNonQuery();
            }
        }

        public void Guncelle()
        {
        }
    }
}