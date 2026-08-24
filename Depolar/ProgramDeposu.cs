using Microsoft.Data.SqlClient;
using RestoranAPI.Models;
using System;
using System.Collections.Generic;
using static RestoranAPI.Controllers.PersonelController;

namespace RestoranAPI.Depolar
{
    public class ProgramDeposu
    {
        private string baglantiMetni;

        public ProgramDeposu(RestoranAPI.Altyapi.VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        public List<ProgramSatiri> HaftayiGetir(DateTime haftaBaslangic)
        {
            var liste = new List<ProgramSatiri>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
    SELECT hp.PersonelNo, p.AdSoyad, p.Gorev, hp.Pazartesi, hp.Sali, hp.Carsamba,
           hp.Persembe, hp.Cuma, hp.Cumartesi, hp.Pazar
    FROM HaftalikProgram hp
    INNER JOIN Personeller p ON hp.PersonelNo = p.PersonelNo
    WHERE hp.HaftaBaslangic = @hafta
    ORDER BY p.AdSoyad", baglanti);
                komut.Parameters.AddWithValue("@hafta", haftaBaslangic.Date);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var satir = new ProgramSatiri();
                    satir.PersonelNo = okuyucu.GetString(0);
                    satir.Personel = okuyucu.GetString(1);
                    satir.Gorev = ((Gorev)okuyucu.GetInt32(2)).ToString();
                    satir.Pazartesi = okuyucu.IsDBNull(3) ? "Seçiniz" : okuyucu.GetString(3);
                    satir.Sali = okuyucu.IsDBNull(4) ? "Seçiniz" : okuyucu.GetString(4);
                    satir.Carsamba = okuyucu.IsDBNull(5) ? "Seçiniz" : okuyucu.GetString(5);
                    satir.Persembe = okuyucu.IsDBNull(6) ? "Seçiniz" : okuyucu.GetString(6);
                    satir.Cuma = okuyucu.IsDBNull(7) ? "Seçiniz" : okuyucu.GetString(7);
                    satir.Cumartesi = okuyucu.IsDBNull(8) ? "Seçiniz" : okuyucu.GetString(8);
                    satir.Pazar = okuyucu.IsDBNull(9) ? "Seçiniz" : okuyucu.GetString(9);
                    liste.Add(satir);
                }
            }

            return liste;
        }

        public void HaftayiKaydet(DateTime haftaBaslangic, List<ProgramSatiri> satirlar)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction())
                {
                    try
                    {
                        var silKomut = new SqlCommand("DELETE FROM HaftalikProgram WHERE HaftaBaslangic = @hafta", baglanti, islem);
                        silKomut.Parameters.AddWithValue("@hafta", haftaBaslangic.Date);
                        silKomut.ExecuteNonQuery();

                        foreach (var satir in satirlar)
                        {
                            var ekleKomut = new SqlCommand(@"INSERT INTO HaftalikProgram
                                (HaftaBaslangic, PersonelNo, Pazartesi, Sali, Carsamba, Persembe, Cuma, Cumartesi, Pazar)
                                VALUES (@hafta, @personelNo, @pzt, @sal, @car, @per, @cum, @cmt, @paz)", baglanti, islem);

                            ekleKomut.Parameters.AddWithValue("@hafta", haftaBaslangic.Date);
                            ekleKomut.Parameters.AddWithValue("@personelNo", satir.PersonelNo);
                            ekleKomut.Parameters.AddWithValue("@pzt", (object)satir.Pazartesi ?? DBNull.Value);
                            ekleKomut.Parameters.AddWithValue("@sal", (object)satir.Sali ?? DBNull.Value);
                            ekleKomut.Parameters.AddWithValue("@car", (object)satir.Carsamba ?? DBNull.Value);
                            ekleKomut.Parameters.AddWithValue("@per", (object)satir.Persembe ?? DBNull.Value);
                            ekleKomut.Parameters.AddWithValue("@cum", (object)satir.Cuma ?? DBNull.Value);
                            ekleKomut.Parameters.AddWithValue("@cmt", (object)satir.Cumartesi ?? DBNull.Value);
                            ekleKomut.Parameters.AddWithValue("@paz", (object)satir.Pazar ?? DBNull.Value);

                            ekleKomut.ExecuteNonQuery();
                        }

                        islem.Commit();
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }
    }
}