using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class StokDeposu
    {
        private string baglantiMetni;

        public StokDeposu(RestoranAPI.Altyapi.VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        private string UrunSorgusu()
        {
            return @"SELECT u.UrunId, u.UrunKodu, u.UrunAdi, u.Kategori, u.Birim,
                            u.MevcutMiktar, u.KritikSeviye, u.BirimFiyat,
                            u.TedarikciId, t.Ad, u.Aktiflik
                     FROM Urunler u
                     LEFT JOIN Tedarikciler t ON u.TedarikciId = t.TedarikciId";
        }

        private Urun UrunOku(SqlDataReader okuyucu)
        {
            var urun = new Urun();
            urun.UrunId = okuyucu.GetInt32(0);
            urun.UrunKodu = okuyucu.GetString(1);
            urun.UrunAdi = okuyucu.GetString(2);
            urun.Kategori = (UrunKategorisi)okuyucu.GetInt32(3);
            urun.Birim = (Birim)okuyucu.GetInt32(4);
            urun.MevcutMiktar = okuyucu.GetDecimal(5);
            urun.KritikSeviye = okuyucu.GetDecimal(6);
            urun.BirimFiyat = okuyucu.IsDBNull(7) ? null : okuyucu.GetDecimal(7);
            urun.TedarikciId = okuyucu.IsDBNull(8) ? null : okuyucu.GetInt32(8);
            urun.TedarikciAdi = okuyucu.IsDBNull(9) ? null : okuyucu.GetString(9);
            urun.Aktiflik = okuyucu.GetBoolean(10);
            return urun;
        }

        public (List<Urun> Kayitlar, int ToplamAdet) SayfaliGetir(
            UrunKategorisi? kategori, bool? sadeceKritik, string arama, int sayfa, int sayfaBoyutu)
        {
            var liste = new List<Urun>();
            int toplam = 0;

            var sartlar = new List<string>();

            if (kategori.HasValue)
            {
                sartlar.Add("u.Kategori = @kategori");
            }
            if (sadeceKritik == true)
            {
                sartlar.Add("u.MevcutMiktar <= u.KritikSeviye");
            }
            if (!string.IsNullOrWhiteSpace(arama))
            {
                sartlar.Add("(u.UrunAdi LIKE @arama OR u.UrunKodu LIKE @arama)");
            }

            string nerede = sartlar.Count > 0 ? " WHERE " + string.Join(" AND ", sartlar) : "";

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var sayimKomut = new SqlCommand(
                    "SELECT COUNT(*) FROM Urunler u" + nerede, baglanti);
                UrunParametreEkle(sayimKomut, kategori, arama);
                toplam = (int)sayimKomut.ExecuteScalar();

                var komut = new SqlCommand(UrunSorgusu() + nerede + @"
                    ORDER BY u.UrunAdi
                    OFFSET @atlanacak ROWS
                    FETCH NEXT @boyut ROWS ONLY", baglanti);

                UrunParametreEkle(komut, kategori, arama);
                komut.Parameters.AddWithValue("@atlanacak", (sayfa - 1) * sayfaBoyutu);
                komut.Parameters.AddWithValue("@boyut", sayfaBoyutu);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add(UrunOku(okuyucu));
                }
            }

            return (liste, toplam);
        }

        private void UrunParametreEkle(SqlCommand komut, UrunKategorisi? kategori, string arama)
        {
            if (kategori.HasValue)
            {
                komut.Parameters.AddWithValue("@kategori", (int)kategori.Value);
            }
            if (!string.IsNullOrWhiteSpace(arama))
            {
                komut.Parameters.AddWithValue("@arama", "%" + arama + "%");
            }
        }

        public Urun KodlaBul(string urunKodu)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(UrunSorgusu() + " WHERE u.UrunKodu = @kod", baglanti);
                komut.Parameters.AddWithValue("@kod", urunKodu);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    return UrunOku(okuyucu);
                }
            }

            return null;
        }

        public bool KodVarMi(string urunKodu)
        {
            return KodlaBul(urunKodu) != null;
        }

        public void UrunEkle(Urun urun, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction())
                {
                    try
                    {
                        var komut = new SqlCommand(@"INSERT INTO Urunler
                            (UrunKodu, UrunAdi, Kategori, Birim, MevcutMiktar, KritikSeviye, BirimFiyat, TedarikciId, Aktiflik)
                            VALUES (@kod, @ad, @kategori, @birim, @miktar, @kritik, @fiyat, @tedarikci, 1);
                            SELECT SCOPE_IDENTITY();", baglanti, islem);

                        komut.Parameters.AddWithValue("@kod", urun.UrunKodu);
                        komut.Parameters.AddWithValue("@ad", urun.UrunAdi);
                        komut.Parameters.AddWithValue("@kategori", (int)urun.Kategori);
                        komut.Parameters.AddWithValue("@birim", (int)urun.Birim);
                        komut.Parameters.AddWithValue("@miktar", urun.MevcutMiktar);
                        komut.Parameters.AddWithValue("@kritik", urun.KritikSeviye);
                        komut.Parameters.AddWithValue("@fiyat", (object)urun.BirimFiyat ?? DBNull.Value);
                        komut.Parameters.AddWithValue("@tedarikci", (object)urun.TedarikciId ?? DBNull.Value);

                        int yeniId = Convert.ToInt32(komut.ExecuteScalar());

                        if (urun.MevcutMiktar > 0)
                        {
                            HareketYaz(baglanti, islem, yeniId, HareketTipi.Giris,
                                urun.MevcutMiktar, 0, urun.MevcutMiktar, kullaniciAdi, "Ürün ilk kaydı");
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

        public void UrunGuncelle(string urunKodu, UrunGuncelleIstek istek)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"UPDATE Urunler SET
                    UrunAdi = @ad, Kategori = @kategori, Birim = @birim,
                    KritikSeviye = @kritik, BirimFiyat = @fiyat,
                    TedarikciId = @tedarikci, Aktiflik = @aktiflik
                    WHERE UrunKodu = @kod", baglanti);

                komut.Parameters.AddWithValue("@kod", urunKodu);
                komut.Parameters.AddWithValue("@ad", istek.UrunAdi);
                komut.Parameters.AddWithValue("@kategori", (int)istek.Kategori);
                komut.Parameters.AddWithValue("@birim", (int)istek.Birim);
                komut.Parameters.AddWithValue("@kritik", istek.KritikSeviye);
                komut.Parameters.AddWithValue("@fiyat", (object)istek.BirimFiyat ?? DBNull.Value);
                komut.Parameters.AddWithValue("@tedarikci", (object)istek.TedarikciId ?? DBNull.Value);
                komut.Parameters.AddWithValue("@aktiflik", istek.Aktiflik);

                komut.ExecuteNonQuery();
            }
        }

        public decimal HareketUygula(string urunKodu, HareketTipi tip, decimal miktar, string aciklama, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var okuKomut = new SqlCommand(
                            "SELECT UrunId, MevcutMiktar FROM Urunler WITH (UPDLOCK, HOLDLOCK) WHERE UrunKodu = @kod",
                            baglanti, islem);
                        okuKomut.Parameters.AddWithValue("@kod", urunKodu);

                        int urunId;
                        decimal onceki;

                        var okuyucu = okuKomut.ExecuteReader();

                        if (!okuyucu.Read())
                        {
                            okuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Ürün bulunamadı.");
                        }

                        urunId = okuyucu.GetInt32(0);
                        onceki = okuyucu.GetDecimal(1);
                        okuyucu.Close();

                        decimal sonraki;

                        if (tip == HareketTipi.Giris)
                        {
                            sonraki = onceki + miktar;
                        }
                        else if (tip == HareketTipi.Sayim)
                        {
                            sonraki = miktar;
                        }
                        else
                        {
                            sonraki = onceki - miktar;

                            if (sonraki < 0)
                            {
                                islem.Rollback();
                                throw new InvalidOperationException(
                                    "Stok yetersiz. Mevcut miktar: " + onceki.ToString("0.##"));
                            }
                        }

                        var guncelleKomut = new SqlCommand(
                            "UPDATE Urunler SET MevcutMiktar = @yeni WHERE UrunId = @id", baglanti, islem);
                        guncelleKomut.Parameters.AddWithValue("@yeni", sonraki);
                        guncelleKomut.Parameters.AddWithValue("@id", urunId);
                        guncelleKomut.ExecuteNonQuery();

                        HareketYaz(baglanti, islem, urunId, tip, miktar, onceki, sonraki, kullaniciAdi, aciklama);

                        islem.Commit();
                        return sonraki;
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch (SqlException hata) when (hata.Number == 1205 || hata.Number == 1222)
                    {
                        islem.Rollback();
                        throw new InvalidOperationException("Bu ürün üzerinde başka bir işlem sürüyor. Lütfen tekrar deneyin.");
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }

        private void HareketYaz(SqlConnection baglanti, SqlTransaction islem, int urunId, HareketTipi tip, decimal miktar, decimal onceki, decimal sonraki, string kullaniciAdi, string aciklama)
        {
            var komut = new SqlCommand(@"INSERT INTO StokHareketleri
                (UrunId, HareketTipi, Miktar, OncekiMiktar, SonrakiMiktar, KullaniciAdi, Aciklama)
                VALUES (@urunId, @tip, @miktar, @onceki, @sonraki, @kullanici, @aciklama)", baglanti, islem);

            komut.Parameters.AddWithValue("@urunId", urunId);
            komut.Parameters.AddWithValue("@tip", (int)tip);
            komut.Parameters.AddWithValue("@miktar", miktar);
            komut.Parameters.AddWithValue("@onceki", onceki);
            komut.Parameters.AddWithValue("@sonraki", sonraki);
            komut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);
            komut.Parameters.AddWithValue("@aciklama", (object)aciklama ?? DBNull.Value);

            komut.ExecuteNonQuery();
        }

        public (List<StokHareketi> Kayitlar, int ToplamAdet) HareketleriGetir( string urunKodu, DateTime? baslangic, DateTime? bitis, int sayfa, int sayfaBoyutu)
        {
            var liste = new List<StokHareketi>();
            int toplam = 0;

            var sartlar = new List<string>();

            if (!string.IsNullOrWhiteSpace(urunKodu))
            {
                sartlar.Add("u.UrunKodu = @kod");
            }
            if (baslangic.HasValue)
            {
                sartlar.Add("CAST(h.Tarih AS DATE) >= @baslangic");
            }
            if (bitis.HasValue)
            {
                sartlar.Add("CAST(h.Tarih AS DATE) <= @bitis");
            }

            string nerede = sartlar.Count > 0 ? " WHERE " + string.Join(" AND ", sartlar) : "";

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var sayimKomut = new SqlCommand(@"
                    SELECT COUNT(*) FROM StokHareketleri h
                    INNER JOIN Urunler u ON h.UrunId = u.UrunId" + nerede, baglanti);
                HareketParametreEkle(sayimKomut, urunKodu, baslangic, bitis);
                toplam = (int)sayimKomut.ExecuteScalar();

                var komut = new SqlCommand(@"
                    SELECT h.HareketId, h.UrunId, u.UrunAdi, h.HareketTipi, h.Miktar,
                           h.OncekiMiktar, h.SonrakiMiktar, h.Tarih, h.KullaniciAdi, h.Aciklama
                    FROM StokHareketleri h
                    INNER JOIN Urunler u ON h.UrunId = u.UrunId" + nerede + @"
                    ORDER BY h.Tarih DESC
                    OFFSET @atlanacak ROWS
                    FETCH NEXT @boyut ROWS ONLY", baglanti);

                HareketParametreEkle(komut, urunKodu, baslangic, bitis);
                komut.Parameters.AddWithValue("@atlanacak", (sayfa - 1) * sayfaBoyutu);
                komut.Parameters.AddWithValue("@boyut", sayfaBoyutu);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var hareket = new StokHareketi();
                    hareket.HareketId = okuyucu.GetInt32(0);
                    hareket.UrunId = okuyucu.GetInt32(1);
                    hareket.UrunAdi = okuyucu.GetString(2);
                    hareket.HareketTipi = (HareketTipi)okuyucu.GetInt32(3);
                    hareket.Miktar = okuyucu.GetDecimal(4);
                    hareket.OncekiMiktar = okuyucu.GetDecimal(5);
                    hareket.SonrakiMiktar = okuyucu.GetDecimal(6);
                    hareket.Tarih = okuyucu.GetDateTime(7);
                    hareket.KullaniciAdi = okuyucu.IsDBNull(8) ? null : okuyucu.GetString(8);
                    hareket.Aciklama = okuyucu.IsDBNull(9) ? null : okuyucu.GetString(9);
                    liste.Add(hareket);
                }
            }

            return (liste, toplam);
        }

        private void HareketParametreEkle(SqlCommand komut, string urunKodu, DateTime? baslangic, DateTime? bitis)
        {
            if (!string.IsNullOrWhiteSpace(urunKodu))
            {
                komut.Parameters.AddWithValue("@kod", urunKodu);
            }
            if (baslangic.HasValue)
            {
                komut.Parameters.AddWithValue("@baslangic", baslangic.Value.Date);
            }
            if (bitis.HasValue)
            {
                komut.Parameters.AddWithValue("@bitis", bitis.Value.Date);
            }
        }

        public List<Urun> KritikSeviyedekiler()
        {
            var liste = new List<Urun>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(UrunSorgusu() + @"
                    WHERE u.Aktiflik = 1 AND u.MevcutMiktar <= u.KritikSeviye
                    ORDER BY (u.MevcutMiktar - u.KritikSeviye)", baglanti);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add(UrunOku(okuyucu));
                }
            }

            return liste;
        }

        public (int ToplamUrun, int KritikSayisi, decimal ToplamDeger) StokOzeti()
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT
                        COUNT(*),
                        ISNULL(SUM(CASE WHEN MevcutMiktar <= KritikSeviye THEN 1 ELSE 0 END), 0),
                        ISNULL(SUM(MevcutMiktar * ISNULL(BirimFiyat, 0)), 0)
                    FROM Urunler
                    WHERE Aktiflik = 1", baglanti);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    return (okuyucu.GetInt32(0), okuyucu.GetInt32(1), okuyucu.GetDecimal(2));
                }
            }

            return (0, 0, 0);
        }
        public (decimal ToplamZayiDegeri, List<(string UrunAdi, decimal Miktar, decimal Deger)> Detaylar) ZayiRaporu(DateTime baslangic, DateTime bitis)
        {
            var detaylar = new List<(string, decimal, decimal)>();
            decimal toplam = 0;

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT
                u.UrunAdi,
                SUM(h.Miktar) AS ToplamMiktar,
                SUM(h.Miktar * ISNULL(u.BirimFiyat, 0)) AS ToplamDeger
            FROM StokHareketleri h
            INNER JOIN Urunler u ON h.UrunId = u.UrunId
            WHERE h.HareketTipi = @zayiTipi
              AND CAST(h.Tarih AS DATE) >= @baslangic
              AND CAST(h.Tarih AS DATE) <= @bitis
            GROUP BY u.UrunAdi
            ORDER BY ToplamDeger DESC", baglanti);

                komut.Parameters.AddWithValue("@zayiTipi", (int)HareketTipi.Zayi);
                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    string ad = okuyucu.GetString(0);
                    decimal miktar = okuyucu.GetDecimal(1);
                    decimal deger = okuyucu.GetDecimal(2);

                    detaylar.Add((ad, miktar, deger));
                    toplam = toplam + deger;
                }
            }

            return (toplam, detaylar);
        }
        public List<(string UrunKodu, string UrunAdi, string Birim, decimal MevcutMiktar, decimal KisiBasiTuketim)> TuketimOranlari(DateTime baslangic, DateTime bitis, int gecmisMusteriSayisi)
        {
            var liste = new List<(string, string, string, decimal, decimal)>();

            if (gecmisMusteriSayisi <= 0)
            {
                return liste;
            }

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT
                u.UrunKodu,
                u.UrunAdi,
                u.Birim,
                u.MevcutMiktar,
                SUM(h.Miktar) AS ToplamCikis
            FROM StokHareketleri h
            INNER JOIN Urunler u ON h.UrunId = u.UrunId
            WHERE h.HareketTipi = @cikisTipi
              AND u.Aktiflik = 1
              AND CAST(h.Tarih AS DATE) >= @baslangic
              AND CAST(h.Tarih AS DATE) <= @bitis
            GROUP BY u.UrunKodu, u.UrunAdi, u.Birim, u.MevcutMiktar
            ORDER BY u.UrunAdi", baglanti);

                komut.Parameters.AddWithValue("@cikisTipi", (int)HareketTipi.Cikis);
                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    string kod = okuyucu.GetString(0);
                    string ad = okuyucu.GetString(1);
                    string birim = ((Birim)okuyucu.GetInt32(2)).ToString();
                    decimal mevcut = okuyucu.GetDecimal(3);
                    decimal toplamCikis = okuyucu.GetDecimal(4);

                    decimal kisiBasi = toplamCikis / gecmisMusteriSayisi;

                    liste.Add((kod, ad, birim, mevcut, kisiBasi));
                }
            }

            return liste;
        }
        public List<Tedarikci> TedarikcileriGetir()
        {
            var liste = new List<Tedarikci>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "SELECT TedarikciId, Ad, Telefon, Aktiflik FROM Tedarikciler ORDER BY Ad", baglanti);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var t = new Tedarikci();
                    t.TedarikciId = okuyucu.GetInt32(0);
                    t.Ad = okuyucu.GetString(1);
                    t.Telefon = okuyucu.IsDBNull(2) ? null : okuyucu.GetString(2);
                    t.Aktiflik = okuyucu.GetBoolean(3);
                    liste.Add(t);
                }
            }

            return liste;
        }

        public void TedarikciEkle(Tedarikci tedarikci)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "INSERT INTO Tedarikciler (Ad, Telefon, Aktiflik) VALUES (@ad, @tel, 1)", baglanti);
                komut.Parameters.AddWithValue("@ad", tedarikci.Ad);
                komut.Parameters.AddWithValue("@tel", (object)tedarikci.Telefon ?? DBNull.Value);

                komut.ExecuteNonQuery();
            }
        }
    }
}