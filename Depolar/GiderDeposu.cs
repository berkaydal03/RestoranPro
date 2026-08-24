using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class GiderDeposu
    {
        private string baglantiMetni;

        public GiderDeposu(RestoranAPI.Altyapi.VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        public (List<Gider> Kayitlar, int ToplamAdet) SayfaliGetir(
            DateTime? baslangic, DateTime? bitis, GiderKategorisi? kategori, int sayfa, int sayfaBoyutu)
        {
            var liste = new List<Gider>();
            int toplam = 0;

            var sartlar = new List<string>();

            if (baslangic.HasValue)
            {
                sartlar.Add("Tarih >= @baslangic");
            }
            if (bitis.HasValue)
            {
                sartlar.Add("Tarih <= @bitis");
            }
            if (kategori.HasValue)
            {
                sartlar.Add("Kategori = @kategori");
            }

            string nerede = sartlar.Count > 0 ? " WHERE " + string.Join(" AND ", sartlar) : "";

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var sayimKomut = new SqlCommand("SELECT COUNT(*) FROM Giderler" + nerede, baglanti);
                ParametreEkle(sayimKomut, baslangic, bitis, kategori);
                toplam = (int)sayimKomut.ExecuteScalar();

                var komut = new SqlCommand(@"
                    SELECT GiderId, Tarih, Kategori, Tutar, Aciklama, TekrarEden, KaydedenKullanici, KayitZamani
                    FROM Giderler" + nerede + @"
                    ORDER BY Tarih DESC, GiderId DESC
                    OFFSET @atlanacak ROWS
                    FETCH NEXT @boyut ROWS ONLY", baglanti);

                ParametreEkle(komut, baslangic, bitis, kategori);
                komut.Parameters.AddWithValue("@atlanacak", (sayfa - 1) * sayfaBoyutu);
                komut.Parameters.AddWithValue("@boyut", sayfaBoyutu);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add(GiderOku(okuyucu));
                }
            }

            return (liste, toplam);
        }

        private Gider GiderOku(SqlDataReader okuyucu)
        {
            var g = new Gider();
            g.GiderId = okuyucu.GetInt32(0);
            g.Tarih = okuyucu.GetDateTime(1);
            g.Kategori = (GiderKategorisi)okuyucu.GetInt32(2);
            g.Tutar = okuyucu.GetDecimal(3);
            g.Aciklama = okuyucu.IsDBNull(4) ? null : okuyucu.GetString(4);
            g.TekrarEden = okuyucu.GetBoolean(5);
            g.KaydedenKullanici = okuyucu.IsDBNull(6) ? null : okuyucu.GetString(6);
            g.KayitZamani = okuyucu.GetDateTime(7);
            return g;
        }

        private void ParametreEkle(SqlCommand komut, DateTime? baslangic, DateTime? bitis, GiderKategorisi? kategori)
        {
            if (baslangic.HasValue)
            {
                komut.Parameters.AddWithValue("@baslangic", baslangic.Value.Date);
            }
            if (bitis.HasValue)
            {
                komut.Parameters.AddWithValue("@bitis", bitis.Value.Date);
            }
            if (kategori.HasValue)
            {
                komut.Parameters.AddWithValue("@kategori", (int)kategori.Value);
            }
        }

        public int Ekle(Gider gider)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"INSERT INTO Giderler
                    (Tarih, Kategori, Tutar, Aciklama, TekrarEden, KaydedenKullanici)
                    VALUES (@tarih, @kategori, @tutar, @aciklama, @tekrar, @kullanici);
                    SELECT SCOPE_IDENTITY();", baglanti);

                komut.Parameters.AddWithValue("@tarih", gider.Tarih.Date);
                komut.Parameters.AddWithValue("@kategori", (int)gider.Kategori);
                komut.Parameters.AddWithValue("@tutar", gider.Tutar);
                komut.Parameters.AddWithValue("@aciklama", (object)gider.Aciklama ?? DBNull.Value);
                komut.Parameters.AddWithValue("@tekrar", gider.TekrarEden);
                komut.Parameters.AddWithValue("@kullanici", (object)gider.KaydedenKullanici ?? DBNull.Value);

                return Convert.ToInt32(komut.ExecuteScalar());
            }
        }

        public bool Sil(int giderId)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand("DELETE FROM Giderler WHERE GiderId = @id", baglanti);
                komut.Parameters.AddWithValue("@id", giderId);

                return komut.ExecuteNonQuery() > 0;
            }
        }

        public (decimal Toplam, List<(string Kategori, decimal Tutar)> Dagilim) AralikOzeti(DateTime baslangic, DateTime bitis)
        {
            decimal toplam = 0;
            var dagilim = new List<(string, decimal)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT Kategori, SUM(Tutar)
                    FROM Giderler
                    WHERE Tarih >= @baslangic AND Tarih <= @bitis
                    GROUP BY Kategori
                    ORDER BY SUM(Tutar) DESC", baglanti);

                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    string kategori = ((GiderKategorisi)okuyucu.GetInt32(0)).ToString();
                    decimal tutar = okuyucu.GetDecimal(1);

                    dagilim.Add((kategori, tutar));
                    toplam = toplam + tutar;
                }
            }

            return (toplam, dagilim);
        }
        /// <summary>
        /// Mükerrer aktarım kontrolü. Günlük ve aylık bordro ayrı ayrı
        /// aktarıldığı için kontrol de ücret tipine göre yapılır; aynı dönemin
        /// günlük bordrosunun aktarılmış olması aylık bordroyu engellemez.
        /// </summary>
        public (bool Var, DateTime Zaman, decimal Tutar, string Kullanici) BordroAktarimiVarMi(DateTime baslangic, DateTime bitis, UcretTipi ucretTipi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT TOP 1 AktarimZamani, Tutar, AktaranKullanici
            FROM BordroAktarimlari
            WHERE IptalEdildi = 0
              AND UcretTipi = @ucretTipi
              AND Baslangic <= @bitis
              AND Bitis >= @baslangic
            ORDER BY AktarimZamani DESC", baglanti);

                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);
                komut.Parameters.AddWithValue("@ucretTipi", (int)ucretTipi);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    return (true,
                        okuyucu.GetDateTime(0),
                        okuyucu.GetDecimal(1),
                        okuyucu.IsDBNull(2) ? "-" : okuyucu.GetString(2));
                }
            }

            return (false, DateTime.MinValue, 0, null);
        }

        public void BordroAktarimiKaydet(DateTime baslangic, DateTime bitis, UcretTipi ucretTipi, int giderId, decimal tutar, int personelSayisi, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"INSERT INTO BordroAktarimlari
            (Baslangic, Bitis, UcretTipi, GiderId, Tutar, PersonelSayisi, AktaranKullanici)
            VALUES (@baslangic, @bitis, @ucretTipi, @giderId, @tutar, @personel, @kullanici)", baglanti);

                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);
                komut.Parameters.AddWithValue("@ucretTipi", (int)ucretTipi);
                komut.Parameters.AddWithValue("@giderId", giderId);
                komut.Parameters.AddWithValue("@tutar", tutar);
                komut.Parameters.AddWithValue("@personel", personelSayisi);
                komut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);

                komut.ExecuteNonQuery();
            }
        }

        public List<(int AktarimId, DateTime Baslangic, DateTime Bitis, UcretTipi UcretTipi, decimal Tutar, int PersonelSayisi, DateTime AktarimZamani, string Kullanici)> BordroAktarimlari()
        {
            var liste = new List<(int, DateTime, DateTime, UcretTipi, decimal, int, DateTime, string)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT AktarimId, Baslangic, Bitis, UcretTipi, Tutar, PersonelSayisi, AktarimZamani, AktaranKullanici
            FROM BordroAktarimlari
            WHERE IptalEdildi = 0
            ORDER BY AktarimZamani DESC", baglanti);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add((
                        okuyucu.GetInt32(0),
                        okuyucu.GetDateTime(1),
                        okuyucu.GetDateTime(2),
                        (UcretTipi)okuyucu.GetInt32(3),
                        okuyucu.GetDecimal(4),
                        okuyucu.GetInt32(5),
                        okuyucu.GetDateTime(6),
                        okuyucu.IsDBNull(7) ? "-" : okuyucu.GetString(7)
                    ));
                }
            }

            return liste;
        }
    }
}