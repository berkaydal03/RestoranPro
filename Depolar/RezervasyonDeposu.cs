using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class RezervasyonDeposu
    {
        private string baglantiMetni;

        public RezervasyonDeposu(IConfiguration config)
        {
            baglantiMetni = config.GetConnectionString("RestoranDB");
        }

        private string SorguMetni()
        {
            return @"SELECT r.RezNo, m.AdSoyad, m.TelNo, r.KisiSayisi, r.RezZaman,
                            r.RezSure, r.RezDurum, r.OzelNot, ma.MasaNo
                     FROM Rezervasyonlar r
                     INNER JOIN Musteriler m ON r.MusteriId = m.MusteriId
                     LEFT JOIN Masalar ma ON r.MasaId = ma.MasaId";
        }

        private Rezervasyon SatirdanOku(SqlDataReader okuyucu)
        {
            var rez = new Rezervasyon();
            rez.RezNo = okuyucu.GetString(0);
            rez.AdSoyad = okuyucu.GetString(1);
            rez.TelNo = okuyucu.GetString(2);
            rez.KisiSayisi = okuyucu.GetInt32(3);
            rez.RezZaman = okuyucu.GetDateTime(4);
            rez.RezSure = okuyucu.IsDBNull(5) ? null : okuyucu.GetString(5);
            rez.RezDurum = (Durum)okuyucu.GetInt32(6);
            rez.OzelNot = okuyucu.IsDBNull(7) ? null : okuyucu.GetString(7);
            rez.AtananMasaNo = okuyucu.IsDBNull(8) ? null : okuyucu.GetString(8);
            return rez;
        }

        public List<Rezervasyon> TumunuGetir()
        {
            var liste = new List<Rezervasyon>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();
                var komut = new SqlCommand(SorguMetni() + " ORDER BY r.RezervasyonId", baglanti);
                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add(SatirdanOku(okuyucu));
                }
            }

            return liste;
        }
        public (List<Rezervasyon> Kayitlar, int ToplamAdet) SayfaliGetir(DateTime? baslangic, DateTime? bitis, Durum? durum, int sayfa, int sayfaBoyutu)
        {
            var liste = new List<Rezervasyon>();
            int toplam = 0;

            var sartlar = new List<string>();

            if (baslangic.HasValue)
            {
                sartlar.Add("CAST(r.RezZaman AS DATE) >= @baslangic");
            }
            if (bitis.HasValue)
            {
                sartlar.Add("CAST(r.RezZaman AS DATE) <= @bitis");
            }
            if (durum.HasValue)
            {
                sartlar.Add("r.RezDurum = @durum");
            }

            string nerede = sartlar.Count > 0 ? " WHERE " + string.Join(" AND ", sartlar) : "";

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var sayimKomut = new SqlCommand("SELECT COUNT(*) FROM Rezervasyonlar r" + nerede, baglanti);
                ParametreEkle(sayimKomut, baslangic, bitis, durum);
                toplam = (int)sayimKomut.ExecuteScalar();

                string sorgu = SorguMetni() + nerede + @"
            ORDER BY r.RezervasyonId
            OFFSET @atlanacak ROWS
            FETCH NEXT @boyut ROWS ONLY";

                var komut = new SqlCommand(sorgu, baglanti);
                ParametreEkle(komut, baslangic, bitis, durum);
                komut.Parameters.AddWithValue("@atlanacak", (sayfa - 1) * sayfaBoyutu);
                komut.Parameters.AddWithValue("@boyut", sayfaBoyutu);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add(SatirdanOku(okuyucu));
                }
            }

            return (liste, toplam);
        }
        public (int ToplamRez, int ToplamMusteri, int IptalEdilen) AralikDetayGetir(DateTime baslangic, DateTime bitis)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT
                ISNULL(SUM(CASE WHEN RezDurum <> 4 THEN 1 ELSE 0 END), 0) AS ToplamRez,
                ISNULL(SUM(CASE WHEN RezDurum <> 4 THEN KisiSayisi ELSE 0 END), 0) AS ToplamMusteri,
                ISNULL(SUM(CASE WHEN RezDurum = 4 THEN 1 ELSE 0 END), 0) AS IptalEdilen
            FROM Rezervasyonlar
            WHERE CAST(RezZaman AS DATE) >= @baslangic
              AND CAST(RezZaman AS DATE) <= @bitis", baglanti);

                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    return (okuyucu.GetInt32(0), okuyucu.GetInt32(1), okuyucu.GetInt32(2));
                }
            }

            return (0, 0, 0);
        }

        public List<(int Saat, int Sayi)> SaatlikDagilimGetir(DateTime baslangic, DateTime bitis)
        {
            var liste = new List<(int, int)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT DATEPART(HOUR, RezZaman) AS Saat, COUNT(*) AS Sayi
            FROM Rezervasyonlar
            WHERE CAST(RezZaman AS DATE) >= @baslangic
              AND CAST(RezZaman AS DATE) <= @bitis
              AND RezDurum <> 4
            GROUP BY DATEPART(HOUR, RezZaman)
            ORDER BY Saat", baglanti);

                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add((okuyucu.GetInt32(0), okuyucu.GetInt32(1)));
                }
            }

            return liste;
        }
        public List<(int Saat, int Sayi)> SaatlikIptalGetir(DateTime baslangic, DateTime bitis)
        {
            var liste = new List<(int, int)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT DATEPART(HOUR, RezZaman) AS Saat, COUNT(*) AS Sayi
            FROM Rezervasyonlar
            WHERE CAST(RezZaman AS DATE) >= @baslangic
              AND CAST(RezZaman AS DATE) <= @bitis
              AND RezDurum = 4
            GROUP BY DATEPART(HOUR, RezZaman)
            ORDER BY Saat", baglanti);

                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add((okuyucu.GetInt32(0), okuyucu.GetInt32(1)));
                }
            }

            return liste;
        }
        private void ParametreEkle(SqlCommand komut, DateTime? baslangic, DateTime? bitis, Durum? durum)
        {
            if (baslangic.HasValue)
            {
                komut.Parameters.AddWithValue("@baslangic", baslangic.Value.Date);
            }
            if (bitis.HasValue)
            {
                komut.Parameters.AddWithValue("@bitis", bitis.Value.Date);
            }
            if (durum.HasValue)
            {
                komut.Parameters.AddWithValue("@durum", (int)durum.Value);
            }
        }

        public Rezervasyon NumaraylaBul(string rezNo)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();
                var komut = new SqlCommand(SorguMetni() + " WHERE r.RezNo = @rezNo", baglanti);
                komut.Parameters.AddWithValue("@rezNo", rezNo);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    return SatirdanOku(okuyucu);
                }
            }

            return null;
        }

        public bool RezVarMi(string rezNo)
        {
            return NumaraylaBul(rezNo) != null;
        }

        public int Sayi()
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();
                var komut = new SqlCommand("SELECT COUNT(*) FROM Rezervasyonlar", baglanti);
                return (int)komut.ExecuteScalar();
            }
        }

        public void Ekle(Rezervasyon rez)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction())
                {
                    try
                    {
                        int musteriId = MusteriBulVeyaEkle(baglanti, islem, rez.AdSoyad, rez.TelNo);
                        object masaId = MasaIdBul(baglanti, islem, rez.AtananMasaNo);

                        var komut = new SqlCommand(@"INSERT INTO Rezervasyonlar
                    (RezNo, MusteriId, MasaId, RezZaman, KisiSayisi, RezSure, RezDurum, OzelNot)
                    VALUES ('GECICI', @musteriId, @masaId, @rezZaman, @kisiSayisi, @rezSure, @rezDurum, @ozelNot);
                    SELECT SCOPE_IDENTITY();", baglanti, islem);

                        komut.Parameters.AddWithValue("@musteriId", musteriId);
                        komut.Parameters.AddWithValue("@masaId", masaId);
                        komut.Parameters.AddWithValue("@rezZaman", rez.RezZaman);
                        komut.Parameters.AddWithValue("@kisiSayisi", rez.KisiSayisi);
                        komut.Parameters.AddWithValue("@rezSure", (object)rez.RezSure ?? DBNull.Value);
                        komut.Parameters.AddWithValue("@rezDurum", (int)rez.RezDurum);
                        komut.Parameters.AddWithValue("@ozelNot", (object)rez.OzelNot ?? DBNull.Value);

                        int yeniId = Convert.ToInt32(komut.ExecuteScalar());
                        rez.RezNo = "R-" + yeniId;

                        var guncelleKomut = new SqlCommand("UPDATE Rezervasyonlar SET RezNo = @rezNo WHERE RezervasyonId = @id", baglanti, islem);
                        guncelleKomut.Parameters.AddWithValue("@rezNo", rez.RezNo);
                        guncelleKomut.Parameters.AddWithValue("@id", yeniId);
                        guncelleKomut.ExecuteNonQuery();

                        islem.Commit();
                    }
                    catch (SqlException hata) when (hata.Message.Contains("zaten rezerve"))
                    {
                        islem.Rollback();
                        throw new InvalidOperationException("Bu masa seçilen saat aralığında başka bir müşteriye ayrılmış. Lütfen tekrar deneyin.");
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }

        public void Sil(Rezervasyon rez)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();
                var komut = new SqlCommand("DELETE FROM Rezervasyonlar WHERE RezNo = @rezNo", baglanti);
                komut.Parameters.AddWithValue("@rezNo", rez.RezNo);
                komut.ExecuteNonQuery();
            }
        }

        public void RezervasyonGuncelle(Rezervasyon rez)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction())
                {
                    try
                    {
                        object masaId = MasaIdBul(baglanti, islem, rez.AtananMasaNo);

                        var komut = new SqlCommand(@"UPDATE Rezervasyonlar SET
                    MasaId = @masaId, RezZaman = @rezZaman, KisiSayisi = @kisiSayisi,
                    RezDurum = @rezDurum, OzelNot = @ozelNot
                    WHERE RezNo = @rezNo", baglanti, islem);

                        komut.Parameters.AddWithValue("@rezNo", rez.RezNo);
                        komut.Parameters.AddWithValue("@masaId", masaId);
                        komut.Parameters.AddWithValue("@rezZaman", rez.RezZaman);
                        komut.Parameters.AddWithValue("@kisiSayisi", rez.KisiSayisi);
                        komut.Parameters.AddWithValue("@rezDurum", (int)rez.RezDurum);
                        komut.Parameters.AddWithValue("@ozelNot", (object)rez.OzelNot ?? DBNull.Value);

                        komut.ExecuteNonQuery();

                        islem.Commit();
                    }
                    catch (SqlException hata) when (hata.Message.Contains("zaten rezerve"))
                    {
                        islem.Rollback();
                        throw new InvalidOperationException("Bu masa seçilen saat aralığında başka bir müşteriye ayrılmış. Lütfen tekrar deneyin.");
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }

        public void Guncelle()
        {
        }

        private int MusteriBulVeyaEkle(SqlConnection baglanti, SqlTransaction islem, string adSoyad, string telNo)
        {
            var bulKomut = new SqlCommand("SELECT MusteriId FROM Musteriler WHERE TelNo = @telNo", baglanti, islem);
            bulKomut.Parameters.AddWithValue("@telNo", telNo);

            object sonuc = bulKomut.ExecuteScalar();

            if (sonuc != null)
            {
                return (int)sonuc;
            }

            var ekleKomut = new SqlCommand("INSERT INTO Musteriler (AdSoyad, TelNo) VALUES (@adSoyad, @telNo); SELECT SCOPE_IDENTITY();", baglanti, islem);
            ekleKomut.Parameters.AddWithValue("@adSoyad", adSoyad);
            ekleKomut.Parameters.AddWithValue("@telNo", telNo);

            return Convert.ToInt32(ekleKomut.ExecuteScalar());
        }
        public int Arsivle(int gunSayisi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("sp_RezervasyonArsivle", baglanti);
                komut.CommandType = System.Data.CommandType.StoredProcedure;
                komut.Parameters.AddWithValue("@GunSayisi", gunSayisi);
                komut.CommandTimeout = 300;

                object sonuc = komut.ExecuteScalar();
                return sonuc == null ? 0 : Convert.ToInt32(sonuc);
            }
        }
        private object MasaIdBul(SqlConnection baglanti, SqlTransaction islem, string masaNo)
        {
            if (string.IsNullOrEmpty(masaNo))
            {
                return DBNull.Value;
            }

            var komut = new SqlCommand("SELECT MasaId FROM Masalar WHERE MasaNo = @masaNo", baglanti, islem);
            komut.Parameters.AddWithValue("@masaNo", masaNo);

            object sonuc = komut.ExecuteScalar();
            return sonuc ?? DBNull.Value;
        }

    }
}