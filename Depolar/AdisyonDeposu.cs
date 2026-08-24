using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class AdisyonDeposu
    {
        private string baglantiMetni;

        public AdisyonDeposu(RestoranAPI.Altyapi.VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        private string AdisyonSorgusu()
        {
            return @"
                SELECT
                    a.AdisyonId, a.AdisyonNo, a.MasaId, ma.MasaNo,
                    a.RezervasyonId, r.RezNo, mu.AdSoyad,
                    a.KisiSayisi, a.AcilisZamani, a.KapanisZamani,
                    a.Durum, a.ToplamTutar, a.OdenenTutar,
                    a.AcanKullanici, a.Aciklama,
                    ISNULL(k.KalemSayisi, 0) AS KalemSayisi
                FROM Adisyonlar a
                INNER JOIN Masalar ma ON a.MasaId = ma.MasaId
                LEFT JOIN Rezervasyonlar r ON a.RezervasyonId = r.RezervasyonId
                LEFT JOIN Musteriler mu ON r.MusteriId = mu.MusteriId
                LEFT JOIN (
                    SELECT AdisyonId, COUNT(*) AS KalemSayisi
                    FROM AdisyonKalemleri
                    WHERE IptalEdildi = 0
                    GROUP BY AdisyonId
                ) k ON a.AdisyonId = k.AdisyonId";
        }

        private Adisyon AdisyonOku(SqlDataReader okuyucu)
        {
            var a = new Adisyon();
            a.AdisyonId = okuyucu.GetInt32(0);
            a.AdisyonNo = okuyucu.GetString(1);
            a.MasaId = okuyucu.GetInt32(2);
            a.MasaNo = okuyucu.GetString(3);
            a.RezervasyonId = okuyucu.IsDBNull(4) ? null : okuyucu.GetInt32(4);
            a.RezNo = okuyucu.IsDBNull(5) ? null : okuyucu.GetString(5);
            a.MusteriAdi = okuyucu.IsDBNull(6) ? null : okuyucu.GetString(6);
            a.KisiSayisi = okuyucu.GetInt32(7);
            a.AcilisZamani = okuyucu.GetDateTime(8);
            a.KapanisZamani = okuyucu.IsDBNull(9) ? null : okuyucu.GetDateTime(9);
            a.Durum = (AdisyonDurumu)okuyucu.GetInt32(10);
            a.ToplamTutar = okuyucu.GetDecimal(11);
            a.OdenenTutar = okuyucu.GetDecimal(12);
            a.AcanKullanici = okuyucu.IsDBNull(13) ? null : okuyucu.GetString(13);
            a.Aciklama = okuyucu.IsDBNull(14) ? null : okuyucu.GetString(14);
            a.KalemSayisi = okuyucu.GetInt32(15);

            a.KalanTutar = a.ToplamTutar - a.OdenenTutar;

            DateTime bitis = a.KapanisZamani ?? DateTime.Now;
            a.GecenDakika = (int)(bitis - a.AcilisZamani).TotalMinutes;

            return a;
        }

        public List<Adisyon> AcikAdisyonlar()
        {
            var liste = new List<Adisyon>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(AdisyonSorgusu() +
                    " WHERE a.Durum = 0 ORDER BY a.AcilisZamani", baglanti);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add(AdisyonOku(okuyucu));
                }
            }

            return liste;
        }

        public Adisyon NumaraylaBul(string adisyonNo)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(AdisyonSorgusu() + " WHERE a.AdisyonNo = @no", baglanti);
                komut.Parameters.AddWithValue("@no", adisyonNo);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    return AdisyonOku(okuyucu);
                }
            }

            return null;
        }

        public Adisyon MasadakiAcikAdisyon(string masaNo)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(AdisyonSorgusu() + @"
            WHERE a.Durum = 0
              AND EXISTS (
                    SELECT 1 FROM AdisyonMasalari am
                    INNER JOIN Masalar m2 ON am.MasaId = m2.MasaId
                    WHERE am.AdisyonId = a.AdisyonId AND m2.MasaNo = @masaNo
              )", baglanti);

                komut.Parameters.AddWithValue("@masaNo", masaNo);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    return AdisyonOku(okuyucu);
                }
            }

            return null;
        }

        public (List<Adisyon> Kayitlar, int ToplamAdet) SayfaliGetir(DateTime? baslangic, DateTime? bitis, AdisyonDurumu? durum, int sayfa, int sayfaBoyutu)
        {
            var liste = new List<Adisyon>();
            int toplam = 0;

            var sartlar = new List<string>();

            if (baslangic.HasValue)
            {
                sartlar.Add("CAST(a.AcilisZamani AS DATE) >= @baslangic");
            }
            if (bitis.HasValue)
            {
                sartlar.Add("CAST(a.AcilisZamani AS DATE) <= @bitis");
            }
            if (durum.HasValue)
            {
                sartlar.Add("a.Durum = @durum");
            }

            string nerede = sartlar.Count > 0 ? " WHERE " + string.Join(" AND ", sartlar) : "";

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var sayimKomut = new SqlCommand(
                    "SELECT COUNT(*) FROM Adisyonlar a" + nerede, baglanti);
                ParametreEkle(sayimKomut, baslangic, bitis, durum);
                toplam = (int)sayimKomut.ExecuteScalar();

                var komut = new SqlCommand(AdisyonSorgusu() + nerede + @"
                    ORDER BY a.AcilisZamani DESC
                    OFFSET @atlanacak ROWS
                    FETCH NEXT @boyut ROWS ONLY", baglanti);

                ParametreEkle(komut, baslangic, bitis, durum);
                komut.Parameters.AddWithValue("@atlanacak", (sayfa - 1) * sayfaBoyutu);
                komut.Parameters.AddWithValue("@boyut", sayfaBoyutu);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add(AdisyonOku(okuyucu));
                }
            }

            return (liste, toplam);
        }

        private void ParametreEkle(SqlCommand komut, DateTime? baslangic, DateTime? bitis, AdisyonDurumu? durum)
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

        public string AdisyonAc(string masaNo, string rezNo, int kisiSayisi, string aciklama, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var masaKomut = new SqlCommand(
    "SELECT MasaId, Aktiflik, Kapasite FROM Masalar WITH (UPDLOCK, HOLDLOCK) WHERE MasaNo = @masaNo",
    baglanti, islem);
                        masaKomut.Parameters.AddWithValue("@masaNo", masaNo);

                        var masaOkuyucu = masaKomut.ExecuteReader();

                        if (!masaOkuyucu.Read())
                        {
                            masaOkuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Masa bulunamadı.");
                        }

                        int masaId = masaOkuyucu.GetInt32(0);
                        bool aktif = masaOkuyucu.GetBoolean(1);
                        int kapasite = masaOkuyucu.GetInt32(2);
                        masaOkuyucu.Close();

                        if (!aktif)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Pasif masaya adisyon açılamaz.");
                        }

                        if (kisiSayisi > kapasite)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException(
                                masaNo + " masası " + kapasite + " kişilik. " + kisiSayisi +
                                " kişi için masa birleştirmeniz gerekiyor.");
                        }

                        var kontrolKomut = new SqlCommand(
                            "SELECT COUNT(*) FROM Adisyonlar WITH (UPDLOCK, HOLDLOCK) WHERE MasaId = @masaId AND Durum = 0",
                            baglanti, islem);
                        kontrolKomut.Parameters.AddWithValue("@masaId", masaId);

                        if ((int)kontrolKomut.ExecuteScalar() > 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Bu masada zaten açık bir adisyon var.");
                        }

                        object rezervasyonId = DBNull.Value;

                        if (!string.IsNullOrWhiteSpace(rezNo))
                        {
                            var rezKomut = new SqlCommand(
                                "SELECT RezervasyonId FROM Rezervasyonlar WHERE RezNo = @rezNo", baglanti, islem);
                            rezKomut.Parameters.AddWithValue("@rezNo", rezNo);

                            object rezSonuc = rezKomut.ExecuteScalar();

                            if (rezSonuc == null)
                            {
                                islem.Rollback();
                                throw new InvalidOperationException("Rezervasyon bulunamadı.");
                            }

                            rezervasyonId = rezSonuc;
                        }

                        var ekleKomut = new SqlCommand(@"INSERT INTO Adisyonlar
                            (AdisyonNo, MasaId, RezervasyonId, KisiSayisi, Durum, AcanKullanici, Aciklama)
                            VALUES ('GECICI', @masaId, @rezId, @kisi, 0, @kullanici, @aciklama);
                            SELECT SCOPE_IDENTITY();", baglanti, islem);

                        ekleKomut.Parameters.AddWithValue("@masaId", masaId);
                        ekleKomut.Parameters.AddWithValue("@rezId", rezervasyonId);
                        ekleKomut.Parameters.AddWithValue("@kisi", kisiSayisi);
                        ekleKomut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);
                        ekleKomut.Parameters.AddWithValue("@aciklama", (object)aciklama ?? DBNull.Value);

                        int yeniId = Convert.ToInt32(ekleKomut.ExecuteScalar());
                        string adisyonNo = "A-" + yeniId;

                        var guncelleKomut = new SqlCommand(
                            "UPDATE Adisyonlar SET AdisyonNo = @no WHERE AdisyonId = @id", baglanti, islem);
                        guncelleKomut.Parameters.AddWithValue("@no", adisyonNo);
                        guncelleKomut.Parameters.AddWithValue("@id", yeniId);
                        guncelleKomut.ExecuteNonQuery();
                        var masaBagKomut = new SqlCommand(
    "INSERT INTO AdisyonMasalari (AdisyonId, MasaId, AnaMasaMi) VALUES (@adisyonId, @masaId, 1)",
    baglanti, islem);
                        masaBagKomut.Parameters.AddWithValue("@adisyonId", yeniId);
                        masaBagKomut.Parameters.AddWithValue("@masaId", masaId);
                        masaBagKomut.ExecuteNonQuery();

                        if (rezervasyonId != DBNull.Value)
                        {
                            var rezGuncelle = new SqlCommand(
                                "UPDATE Rezervasyonlar SET RezDurum = 2 WHERE RezervasyonId = @rezId AND RezDurum IN (0, 1)",
                                baglanti, islem);
                            rezGuncelle.Parameters.AddWithValue("@rezId", rezervasyonId);
                            rezGuncelle.ExecuteNonQuery();
                        }

                        islem.Commit();
                        return adisyonNo;
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch (SqlException hata) when (hata.Number == 1205 || hata.Number == 1222)
                    {
                        islem.Rollback();
                        throw new InvalidOperationException("Bu masa üzerinde başka bir işlem sürüyor. Lütfen tekrar deneyin.");
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }
        public void AdisyonaMasaEkle(string adisyonNo, string masaNo, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var adisyonKomut = new SqlCommand(
                            "SELECT AdisyonId, Durum FROM Adisyonlar WITH (UPDLOCK, HOLDLOCK) WHERE AdisyonNo = @no",
                            baglanti, islem);
                        adisyonKomut.Parameters.AddWithValue("@no", adisyonNo);

                        var aOkuyucu = adisyonKomut.ExecuteReader();

                        if (!aOkuyucu.Read())
                        {
                            aOkuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Adisyon bulunamadı.");
                        }

                        int adisyonId = aOkuyucu.GetInt32(0);
                        int durum = aOkuyucu.GetInt32(1);
                        aOkuyucu.Close();

                        if (durum != 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Kapanmış adisyona masa eklenemez.");
                        }

                        var masaKomut = new SqlCommand(
                            "SELECT MasaId, Aktiflik FROM Masalar WITH (UPDLOCK, HOLDLOCK) WHERE MasaNo = @masaNo",
                            baglanti, islem);
                        masaKomut.Parameters.AddWithValue("@masaNo", masaNo);

                        var mOkuyucu = masaKomut.ExecuteReader();

                        if (!mOkuyucu.Read())
                        {
                            mOkuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Masa bulunamadı.");
                        }

                        int masaId = mOkuyucu.GetInt32(0);
                        bool aktif = mOkuyucu.GetBoolean(1);
                        mOkuyucu.Close();

                        if (!aktif)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Pasif masa birleştirilemez.");
                        }

                        var doluKomut = new SqlCommand(@"
                    SELECT COUNT(*)
                    FROM AdisyonMasalari am WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN Adisyonlar a ON am.AdisyonId = a.AdisyonId
                    WHERE am.MasaId = @masaId AND a.Durum = 0", baglanti, islem);
                        doluKomut.Parameters.AddWithValue("@masaId", masaId);

                        if ((int)doluKomut.ExecuteScalar() > 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException(masaNo + " masası şu anda dolu.");
                        }

                        var ekleKomut = new SqlCommand(
                            "INSERT INTO AdisyonMasalari (AdisyonId, MasaId, AnaMasaMi) VALUES (@adisyonId, @masaId, 0)",
                            baglanti, islem);
                        ekleKomut.Parameters.AddWithValue("@adisyonId", adisyonId);
                        ekleKomut.Parameters.AddWithValue("@masaId", masaId);
                        ekleKomut.ExecuteNonQuery();

                        islem.Commit();
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch (SqlException hata) when (hata.Number == 1205 || hata.Number == 1222)
                    {
                        islem.Rollback();
                        throw new InvalidOperationException("Bu masa üzerinde başka bir işlem sürüyor. Lütfen tekrar deneyin.");
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }

        public void AdisyondanMasaCikar(string adisyonNo, string masaNo)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var kontrolKomut = new SqlCommand(@"
                    SELECT am.AnaMasaMi, a.Durum
                    FROM AdisyonMasalari am WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN Adisyonlar a ON am.AdisyonId = a.AdisyonId
                    INNER JOIN Masalar m ON am.MasaId = m.MasaId
                    WHERE a.AdisyonNo = @no AND m.MasaNo = @masaNo", baglanti, islem);

                        kontrolKomut.Parameters.AddWithValue("@no", adisyonNo);
                        kontrolKomut.Parameters.AddWithValue("@masaNo", masaNo);

                        var okuyucu = kontrolKomut.ExecuteReader();

                        if (!okuyucu.Read())
                        {
                            okuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Bu masa bu adisyona bağlı değil.");
                        }

                        bool anaMasa = okuyucu.GetBoolean(0);
                        int durum = okuyucu.GetInt32(1);
                        okuyucu.Close();

                        if (durum != 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Kapanmış adisyondan masa çıkarılamaz.");
                        }

                        if (anaMasa)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Ana masa adisyondan çıkarılamaz.");
                        }

                        var silKomut = new SqlCommand(@"
                    DELETE am
                    FROM AdisyonMasalari am
                    INNER JOIN Adisyonlar a ON am.AdisyonId = a.AdisyonId
                    INNER JOIN Masalar m ON am.MasaId = m.MasaId
                    WHERE a.AdisyonNo = @no AND m.MasaNo = @masaNo", baglanti, islem);

                        silKomut.Parameters.AddWithValue("@no", adisyonNo);
                        silKomut.Parameters.AddWithValue("@masaNo", masaNo);
                        silKomut.ExecuteNonQuery();

                        islem.Commit();
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch (SqlException hata) when (hata.Number == 1205 || hata.Number == 1222)
                    {
                        islem.Rollback();
                        throw new InvalidOperationException("Bu masa üzerinde başka bir işlem sürüyor. Lütfen tekrar deneyin.");
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }
        public int KisiSayisiGuncelle(string adisyonNo, int yeniKisiSayisi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var kontrolKomut = new SqlCommand(@"
                    SELECT a.AdisyonId, a.Durum,
                           ISNULL(SUM(m.Kapasite), 0) AS ToplamKapasite
                    FROM Adisyonlar a WITH (UPDLOCK, HOLDLOCK)
                    LEFT JOIN AdisyonMasalari am WITH (UPDLOCK, HOLDLOCK) ON a.AdisyonId = am.AdisyonId
                    LEFT JOIN Masalar m ON am.MasaId = m.MasaId
                    WHERE a.AdisyonNo = @no
                    GROUP BY a.AdisyonId, a.Durum", baglanti, islem);

                        kontrolKomut.Parameters.AddWithValue("@no", adisyonNo);

                        var okuyucu = kontrolKomut.ExecuteReader();

                        if (!okuyucu.Read())
                        {
                            okuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Adisyon bulunamadı.");
                        }

                        int adisyonId = okuyucu.GetInt32(0);
                        int durum = okuyucu.GetInt32(1);
                        int toplamKapasite = okuyucu.GetInt32(2);
                        okuyucu.Close();

                        if (durum != 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Kapanmış adisyon güncellenemez.");
                        }

                        if (yeniKisiSayisi > toplamKapasite)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException(
                                "Toplam masa kapasitesi " + toplamKapasite + " kişi. " +
                                yeniKisiSayisi + " kişi için masa eklemeniz gerekiyor.");
                        }

                        var guncelleKomut = new SqlCommand(
                            "UPDATE Adisyonlar SET KisiSayisi = @kisi WHERE AdisyonId = @id", baglanti, islem);
                        guncelleKomut.Parameters.AddWithValue("@kisi", yeniKisiSayisi);
                        guncelleKomut.Parameters.AddWithValue("@id", adisyonId);
                        guncelleKomut.ExecuteNonQuery();

                        islem.Commit();
                        return toplamKapasite;
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch (SqlException hata) when (hata.Number == 1205 || hata.Number == 1222)
                    {
                        islem.Rollback();
                        throw new InvalidOperationException("Bu adisyon üzerinde başka bir işlem sürüyor. Lütfen tekrar deneyin.");
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }

        public (List<string> Masalar, int ToplamKapasite) AdisyonMasalari(string adisyonNo)
        {
            var masalar = new List<string>();
            int kapasite = 0;

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT m.MasaNo, m.Kapasite
            FROM AdisyonMasalari am
            INNER JOIN Adisyonlar a ON am.AdisyonId = a.AdisyonId
            INNER JOIN Masalar m ON am.MasaId = m.MasaId
            WHERE a.AdisyonNo = @no
            ORDER BY am.AnaMasaMi DESC, m.MasaNo", baglanti);

                komut.Parameters.AddWithValue("@no", adisyonNo);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    masalar.Add(okuyucu.GetString(0));
                    kapasite = kapasite + okuyucu.GetInt32(1);
                }
            }

            return (masalar, kapasite);
        }
        public List<AdisyonKalemi> KalemleriGetir(string adisyonNo, bool iptalleriDahilEt)
        {
            var liste = new List<AdisyonKalemi>();

            string iptalSarti = iptalleriDahilEt ? "" : " AND k.IptalEdildi = 0";

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT k.KalemId, k.AdisyonId, k.MenuUrunId, m.MenuKodu, m.Ad,
                           k.Adet, k.BirimFiyat, k.ToplamFiyat, k.EklenmeZamani,
                           k.EkleyenKullanici, k.IptalEdildi, k.Aciklama
                    FROM AdisyonKalemleri k
                    INNER JOIN Adisyonlar a ON k.AdisyonId = a.AdisyonId
                    INNER JOIN MenuUrunleri m ON k.MenuUrunId = m.MenuUrunId
                    WHERE a.AdisyonNo = @no" + iptalSarti + @"
                    ORDER BY k.EklenmeZamani", baglanti);

                komut.Parameters.AddWithValue("@no", adisyonNo);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var k = new AdisyonKalemi();
                    k.KalemId = okuyucu.GetInt32(0);
                    k.AdisyonId = okuyucu.GetInt32(1);
                    k.MenuUrunId = okuyucu.GetInt32(2);
                    k.MenuKodu = okuyucu.GetString(3);
                    k.UrunAdi = okuyucu.GetString(4);
                    k.Adet = okuyucu.GetInt32(5);
                    k.BirimFiyat = okuyucu.GetDecimal(6);
                    k.ToplamFiyat = okuyucu.GetDecimal(7);
                    k.EklenmeZamani = okuyucu.GetDateTime(8);
                    k.EkleyenKullanici = okuyucu.IsDBNull(9) ? null : okuyucu.GetString(9);
                    k.IptalEdildi = okuyucu.GetBoolean(10);
                    k.Aciklama = okuyucu.IsDBNull(11) ? null : okuyucu.GetString(11);
                    liste.Add(k);
                }
            }

            return liste;
        }

        public (int KalemId, decimal ToplamTutar) KalemEkle(string adisyonNo, string menuKodu, int adet, string aciklama, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var adisyonKomut = new SqlCommand(
                            "SELECT AdisyonId, Durum FROM Adisyonlar WITH (UPDLOCK, HOLDLOCK) WHERE AdisyonNo = @no",
                            baglanti, islem);
                        adisyonKomut.Parameters.AddWithValue("@no", adisyonNo);

                        var aOkuyucu = adisyonKomut.ExecuteReader();

                        if (!aOkuyucu.Read())
                        {
                            aOkuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Adisyon bulunamadı.");
                        }

                        int adisyonId = aOkuyucu.GetInt32(0);
                        int durum = aOkuyucu.GetInt32(1);
                        aOkuyucu.Close();

                        if (durum != 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Kapanmış adisyona ürün eklenemez.");
                        }

                        var menuKomut = new SqlCommand(
                            "SELECT MenuUrunId, SatisFiyati, Aktiflik FROM MenuUrunleri WHERE MenuKodu = @kod",
                            baglanti, islem);
                        menuKomut.Parameters.AddWithValue("@kod", menuKodu);

                        var mOkuyucu = menuKomut.ExecuteReader();

                        if (!mOkuyucu.Read())
                        {
                            mOkuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Menü ürünü bulunamadı.");
                        }

                        int menuUrunId = mOkuyucu.GetInt32(0);
                        decimal birimFiyat = mOkuyucu.GetDecimal(1);
                        bool menuAktif = mOkuyucu.GetBoolean(2);
                        mOkuyucu.Close();

                        if (!menuAktif)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Pasif menü ürünü sipariş edilemez.");
                        }

                        StokDus(baglanti, islem, menuUrunId, adet, adisyonNo, kullaniciAdi);

                        decimal toplamFiyat = birimFiyat * adet;

                        var ekleKomut = new SqlCommand(@"INSERT INTO AdisyonKalemleri
                            (AdisyonId, MenuUrunId, Adet, BirimFiyat, ToplamFiyat, EkleyenKullanici, Aciklama)
                            VALUES (@adisyonId, @menuId, @adet, @birim, @toplam, @kullanici, @aciklama);
                            SELECT SCOPE_IDENTITY();", baglanti, islem);

                        ekleKomut.Parameters.AddWithValue("@adisyonId", adisyonId);
                        ekleKomut.Parameters.AddWithValue("@menuId", menuUrunId);
                        ekleKomut.Parameters.AddWithValue("@adet", adet);
                        ekleKomut.Parameters.AddWithValue("@birim", birimFiyat);
                        ekleKomut.Parameters.AddWithValue("@toplam", toplamFiyat);
                        ekleKomut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);
                        ekleKomut.Parameters.AddWithValue("@aciklama", (object)aciklama ?? DBNull.Value);

                        int kalemId = Convert.ToInt32(ekleKomut.ExecuteScalar());

                        decimal yeniToplam = ToplamiGuncelle(baglanti, islem, adisyonId);

                        islem.Commit();
                        return (kalemId, yeniToplam);
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch (SqlException hata) when (hata.Number == 1205 || hata.Number == 1222)
                    {
                        islem.Rollback();
                        throw new InvalidOperationException("İşlem çakışması oluştu. Lütfen tekrar deneyin.");
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }
        private string AdisyonEtiketiUret(SqlConnection baglanti, SqlTransaction islem, string adisyonNo)
        {
            var komut = new SqlCommand(@"
        SELECT ma.MasaNo, r.RezNo
        FROM Adisyonlar a
        INNER JOIN Masalar ma ON a.MasaId = ma.MasaId
        LEFT JOIN Rezervasyonlar r ON a.RezervasyonId = r.RezervasyonId
        WHERE a.AdisyonNo = @no", baglanti, islem);

            komut.Parameters.AddWithValue("@no", adisyonNo);

            var okuyucu = komut.ExecuteReader();

            string masaNo = null;
            string rezNo = null;

            if (okuyucu.Read())
            {
                masaNo = okuyucu.GetString(0);
                rezNo = okuyucu.IsDBNull(1) ? null : okuyucu.GetString(1);
            }

            okuyucu.Close();

            if (masaNo == null)
            {
                return adisyonNo;
            }

            if (string.IsNullOrWhiteSpace(rezNo))
            {
                return masaNo + " · rezervasyonsuz · " + adisyonNo;
            }

            return rezNo + " · " + masaNo + " · " + adisyonNo;
        }
        private void StokDus(SqlConnection baglanti, SqlTransaction islem, int menuUrunId, int adet, string adisyonNo, string kullaniciAdi)
        {
            string etiket = AdisyonEtiketiUret(baglanti, islem, adisyonNo);
            var receteKomut = new SqlCommand(@"
                SELECT r.UrunId, u.UrunAdi, r.Miktar, u.MevcutMiktar
                FROM Receteler r
                INNER JOIN Urunler u WITH (UPDLOCK, HOLDLOCK) ON r.UrunId = u.UrunId
                WHERE r.MenuUrunId = @menuId", baglanti, islem);

            receteKomut.Parameters.AddWithValue("@menuId", menuUrunId);

            var malzemeler = new List<(int UrunId, string UrunAdi, decimal Gerekli, decimal Mevcut)>();

            var okuyucu = receteKomut.ExecuteReader();

            while (okuyucu.Read())
            {
                malzemeler.Add((
                    okuyucu.GetInt32(0),
                    okuyucu.GetString(1),
                    okuyucu.GetDecimal(2) * adet,
                    okuyucu.GetDecimal(3)
                ));
            }

            okuyucu.Close();

            if (malzemeler.Count == 0)
            {
                return;
            }

            foreach (var m in malzemeler)
            {
                if (m.Mevcut < m.Gerekli)
                {
                    throw new InvalidOperationException(
                        m.UrunAdi + " stoğu yetersiz. Gerekli: " + m.Gerekli.ToString("0.###") +
                        ", Mevcut: " + m.Mevcut.ToString("0.###"));
                }
            }

            foreach (var m in malzemeler)
            {
                decimal yeniMiktar = m.Mevcut - m.Gerekli;

                var guncelleKomut = new SqlCommand(
                    "UPDATE Urunler SET MevcutMiktar = @yeni WHERE UrunId = @id", baglanti, islem);
                guncelleKomut.Parameters.AddWithValue("@yeni", yeniMiktar);
                guncelleKomut.Parameters.AddWithValue("@id", m.UrunId);
                guncelleKomut.ExecuteNonQuery();

                var hareketKomut = new SqlCommand(@"INSERT INTO StokHareketleri
                    (UrunId, HareketTipi, Miktar, OncekiMiktar, SonrakiMiktar, KullaniciAdi, Aciklama)
                    VALUES (@urunId, @tip, @miktar, @onceki, @sonraki, @kullanici, @aciklama)", baglanti, islem);

                hareketKomut.Parameters.AddWithValue("@urunId", m.UrunId);
                hareketKomut.Parameters.AddWithValue("@tip", (int)HareketTipi.Cikis);
                hareketKomut.Parameters.AddWithValue("@miktar", m.Gerekli);
                hareketKomut.Parameters.AddWithValue("@onceki", m.Mevcut);
                hareketKomut.Parameters.AddWithValue("@sonraki", yeniMiktar);
                hareketKomut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);
                hareketKomut.Parameters.AddWithValue("@aciklama", etiket + " siparişi");

                hareketKomut.ExecuteNonQuery();
            }
        }

        private void StokGeriYukle(SqlConnection baglanti, SqlTransaction islem, int menuUrunId, int adet, string adisyonNo, string kullaniciAdi)
        {
            string etiket = AdisyonEtiketiUret(baglanti, islem, adisyonNo);
            var receteKomut = new SqlCommand(@"
                SELECT r.UrunId, r.Miktar, u.MevcutMiktar
                FROM Receteler r
                INNER JOIN Urunler u WITH (UPDLOCK, HOLDLOCK) ON r.UrunId = u.UrunId
                WHERE r.MenuUrunId = @menuId", baglanti, islem);

            receteKomut.Parameters.AddWithValue("@menuId", menuUrunId);

            var malzemeler = new List<(int UrunId, decimal Miktar, decimal Mevcut)>();

            var okuyucu = receteKomut.ExecuteReader();

            while (okuyucu.Read())
            {
                malzemeler.Add((
                    okuyucu.GetInt32(0),
                    okuyucu.GetDecimal(1) * adet,
                    okuyucu.GetDecimal(2)
                ));
            }

            okuyucu.Close();

            foreach (var m in malzemeler)
            {
                decimal yeniMiktar = m.Mevcut + m.Miktar;

                var guncelleKomut = new SqlCommand(
                    "UPDATE Urunler SET MevcutMiktar = @yeni WHERE UrunId = @id", baglanti, islem);
                guncelleKomut.Parameters.AddWithValue("@yeni", yeniMiktar);
                guncelleKomut.Parameters.AddWithValue("@id", m.UrunId);
                guncelleKomut.ExecuteNonQuery();

                var hareketKomut = new SqlCommand(@"INSERT INTO StokHareketleri
                    (UrunId, HareketTipi, Miktar, OncekiMiktar, SonrakiMiktar, KullaniciAdi, Aciklama)
                    VALUES (@urunId, @tip, @miktar, @onceki, @sonraki, @kullanici, @aciklama)", baglanti, islem);

                hareketKomut.Parameters.AddWithValue("@urunId", m.UrunId);
                hareketKomut.Parameters.AddWithValue("@tip", (int)HareketTipi.Giris);
                hareketKomut.Parameters.AddWithValue("@miktar", m.Miktar);
                hareketKomut.Parameters.AddWithValue("@onceki", m.Mevcut);
                hareketKomut.Parameters.AddWithValue("@sonraki", yeniMiktar);
                hareketKomut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);
                hareketKomut.Parameters.AddWithValue("@aciklama", etiket + " sipariş iptali");

                hareketKomut.ExecuteNonQuery();
            }
        }

        private decimal ToplamiGuncelle(SqlConnection baglanti, SqlTransaction islem, int adisyonId)
        {
            var toplamKomut = new SqlCommand(@"
                SELECT ISNULL(SUM(ToplamFiyat), 0)
                FROM AdisyonKalemleri
                WHERE AdisyonId = @id AND IptalEdildi = 0", baglanti, islem);

            toplamKomut.Parameters.AddWithValue("@id", adisyonId);

            decimal toplam = (decimal)toplamKomut.ExecuteScalar();

            var guncelleKomut = new SqlCommand(
                "UPDATE Adisyonlar SET ToplamTutar = @toplam WHERE AdisyonId = @id", baglanti, islem);
            guncelleKomut.Parameters.AddWithValue("@toplam", toplam);
            guncelleKomut.Parameters.AddWithValue("@id", adisyonId);
            guncelleKomut.ExecuteNonQuery();

            return toplam;
        }

        public decimal KalemIptal(int kalemId, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var kalemKomut = new SqlCommand(@"
                            SELECT k.AdisyonId, k.MenuUrunId, k.Adet, k.IptalEdildi, a.Durum, a.AdisyonNo
                            FROM AdisyonKalemleri k WITH (UPDLOCK, HOLDLOCK)
                            INNER JOIN Adisyonlar a ON k.AdisyonId = a.AdisyonId
                            WHERE k.KalemId = @id", baglanti, islem);

                        kalemKomut.Parameters.AddWithValue("@id", kalemId);

                        var okuyucu = kalemKomut.ExecuteReader();

                        if (!okuyucu.Read())
                        {
                            okuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Sipariş kalemi bulunamadı.");
                        }

                        int adisyonId = okuyucu.GetInt32(0);
                        int menuUrunId = okuyucu.GetInt32(1);
                        int adet = okuyucu.GetInt32(2);
                        bool zatenIptal = okuyucu.GetBoolean(3);
                        int adisyonDurum = okuyucu.GetInt32(4);
                        string adisyonNo = okuyucu.GetString(5);
                        okuyucu.Close();

                        if (zatenIptal)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Bu kalem zaten iptal edilmiş.");
                        }

                        if (adisyonDurum != 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Kapanmış adisyonda kalem iptal edilemez.");
                        }

                        var iptalKomut = new SqlCommand(
                            "UPDATE AdisyonKalemleri SET IptalEdildi = 1 WHERE KalemId = @id", baglanti, islem);
                        iptalKomut.Parameters.AddWithValue("@id", kalemId);
                        iptalKomut.ExecuteNonQuery();

                        StokGeriYukle(baglanti, islem, menuUrunId, adet, adisyonNo, kullaniciAdi);

                        decimal yeniToplam = ToplamiGuncelle(baglanti, islem, adisyonId);

                        islem.Commit();
                        return yeniToplam;
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }

        public List<Odeme> OdemeleriGetir(string adisyonNo)
        {
            var liste = new List<Odeme>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT o.OdemeId, o.AdisyonId, o.Tutar, o.OdemeTipi, o.Zaman, o.AlanKullanici
                    FROM Odemeler o
                    INNER JOIN Adisyonlar a ON o.AdisyonId = a.AdisyonId
                    WHERE a.AdisyonNo = @no
                    ORDER BY o.Zaman", baglanti);

                komut.Parameters.AddWithValue("@no", adisyonNo);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var o = new Odeme();
                    o.OdemeId = okuyucu.GetInt32(0);
                    o.AdisyonId = okuyucu.GetInt32(1);
                    o.Tutar = okuyucu.GetDecimal(2);
                    o.OdemeTipi = (OdemeTipi)okuyucu.GetInt32(3);
                    o.Zaman = okuyucu.GetDateTime(4);
                    o.AlanKullanici = okuyucu.IsDBNull(5) ? null : okuyucu.GetString(5);
                    liste.Add(o);
                }
            }

            return liste;
        }

        public (decimal OdenenToplam, decimal Kalan, bool TamamlandiMi) OdemeAl(string adisyonNo, decimal tutar, OdemeTipi tip, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var adisyonKomut = new SqlCommand(
                            "SELECT AdisyonId, Durum, ToplamTutar, OdenenTutar FROM Adisyonlar WITH (UPDLOCK, HOLDLOCK) WHERE AdisyonNo = @no",
                            baglanti, islem);
                        adisyonKomut.Parameters.AddWithValue("@no", adisyonNo);

                        var okuyucu = adisyonKomut.ExecuteReader();

                        if (!okuyucu.Read())
                        {
                            okuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Adisyon bulunamadı.");
                        }

                        int adisyonId = okuyucu.GetInt32(0);
                        int durum = okuyucu.GetInt32(1);
                        decimal toplamTutar = okuyucu.GetDecimal(2);
                        decimal odenenTutar = okuyucu.GetDecimal(3);
                        okuyucu.Close();

                        if (durum != 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Kapanmış adisyona ödeme alınamaz.");
                        }

                        decimal kalan = toplamTutar - odenenTutar;

                        if (tutar > kalan)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException(
                                "Ödeme tutarı kalan borçtan fazla olamaz. Kalan: " + kalan.ToString("0.00") + " ₺");
                        }

                        var odemeKomut = new SqlCommand(@"INSERT INTO Odemeler
                            (AdisyonId, Tutar, OdemeTipi, AlanKullanici)
                            VALUES (@adisyonId, @tutar, @tip, @kullanici)", baglanti, islem);

                        odemeKomut.Parameters.AddWithValue("@adisyonId", adisyonId);
                        odemeKomut.Parameters.AddWithValue("@tutar", tutar);
                        odemeKomut.Parameters.AddWithValue("@tip", (int)tip);
                        odemeKomut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);
                        odemeKomut.ExecuteNonQuery();

                        decimal yeniOdenen = odenenTutar + tutar;
                        decimal yeniKalan = toplamTutar - yeniOdenen;
                        bool tamamlandi = yeniKalan <= 0;

                        var guncelleKomut = new SqlCommand(
                            "UPDATE Adisyonlar SET OdenenTutar = @odenen WHERE AdisyonId = @id", baglanti, islem);
                        guncelleKomut.Parameters.AddWithValue("@odenen", yeniOdenen);
                        guncelleKomut.Parameters.AddWithValue("@id", adisyonId);
                        guncelleKomut.ExecuteNonQuery();

                        islem.Commit();
                        return (yeniOdenen, yeniKalan, tamamlandi);
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }

        public void AdisyonKapat(string adisyonNo, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    try
                    {
                        var komut = new SqlCommand(
                            "SELECT AdisyonId, Durum, ToplamTutar, OdenenTutar, RezervasyonId FROM Adisyonlar WITH (UPDLOCK, HOLDLOCK) WHERE AdisyonNo = @no",
                            baglanti, islem);
                        komut.Parameters.AddWithValue("@no", adisyonNo);

                        var okuyucu = komut.ExecuteReader();

                        if (!okuyucu.Read())
                        {
                            okuyucu.Close();
                            islem.Rollback();
                            throw new InvalidOperationException("Adisyon bulunamadı.");
                        }

                        int adisyonId = okuyucu.GetInt32(0);
                        int durum = okuyucu.GetInt32(1);
                        decimal toplam = okuyucu.GetDecimal(2);
                        decimal odenen = okuyucu.GetDecimal(3);
                        object rezId = okuyucu.IsDBNull(4) ? null : okuyucu.GetInt32(4);
                        okuyucu.Close();

                        if (durum != 0)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Bu adisyon zaten kapanmış.");
                        }

                        if (odenen < toplam)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException(
                                "Ödenmemiş tutar var. Kalan: " + (toplam - odenen).ToString("0.00") + " ₺");
                        }

                        var kapatKomut = new SqlCommand(
                            "UPDATE Adisyonlar SET Durum = 1, KapanisZamani = GETDATE() WHERE AdisyonId = @id",
                            baglanti, islem);
                        kapatKomut.Parameters.AddWithValue("@id", adisyonId);
                        kapatKomut.ExecuteNonQuery();

                        if (rezId != null)
                        {
                            var rezKomut = new SqlCommand(
                                "UPDATE Rezervasyonlar SET RezDurum = 3 WHERE RezervasyonId = @rezId", baglanti, islem);
                            rezKomut.Parameters.AddWithValue("@rezId", rezId);
                            rezKomut.ExecuteNonQuery();
                        }

                        islem.Commit();
                    }
                    catch (InvalidOperationException)
                    {
                        throw;
                    }
                    catch
                    {
                        islem.Rollback();
                        throw;
                    }
                }
            }
        }

        public (decimal ToplamCiro, int AdisyonSayisi, decimal OrtalamaFis, int ToplamMusteri, List<(string Tip, decimal Tutar, int Adet)> OdemeDagilimi) GunSonuOzeti(DateTime tarih)
        {
            decimal ciro = 0;
            int adisyonSayisi = 0;
            int musteri = 0;
            var dagilim = new List<(string, decimal, int)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var ozetKomut = new SqlCommand(@"
                    SELECT
                        ISNULL(SUM(ToplamTutar), 0),
                        COUNT(*),
                        ISNULL(SUM(KisiSayisi), 0)
                    FROM Adisyonlar
                    WHERE CAST(AcilisZamani AS DATE) = @tarih AND Durum = 1", baglanti);

                ozetKomut.Parameters.AddWithValue("@tarih", tarih.Date);

                var okuyucu = ozetKomut.ExecuteReader();

                if (okuyucu.Read())
                {
                    ciro = okuyucu.GetDecimal(0);
                    adisyonSayisi = okuyucu.GetInt32(1);
                    musteri = okuyucu.GetInt32(2);
                }

                okuyucu.Close();

                var dagilimKomut = new SqlCommand(@"
                    SELECT o.OdemeTipi, SUM(o.Tutar), COUNT(*)
                    FROM Odemeler o
                    WHERE CAST(o.Zaman AS DATE) = @tarih
                    GROUP BY o.OdemeTipi
                    ORDER BY o.OdemeTipi", baglanti);

                dagilimKomut.Parameters.AddWithValue("@tarih", tarih.Date);

                var dOkuyucu = dagilimKomut.ExecuteReader();

                while (dOkuyucu.Read())
                {
                    dagilim.Add((
                        ((OdemeTipi)dOkuyucu.GetInt32(0)).ToString(),
                        dOkuyucu.GetDecimal(1),
                        dOkuyucu.GetInt32(2)
                    ));
                }
            }

            decimal ortalama = adisyonSayisi > 0 ? Math.Round(ciro / adisyonSayisi, 2) : 0;

            return (ciro, adisyonSayisi, ortalama, musteri, dagilim);
        }

        public List<(string MenuKodu, string UrunAdi, int ToplamAdet, decimal ToplamTutar)> CokSatanlar(DateTime baslangic, DateTime bitis, int adet)
        {
            var liste = new List<(string, string, int, decimal)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT TOP (@adet)
                        m.MenuKodu, m.Ad,
                        SUM(k.Adet) AS ToplamAdet,
                        SUM(k.ToplamFiyat) AS ToplamTutar
                    FROM AdisyonKalemleri k
                    INNER JOIN Adisyonlar a ON k.AdisyonId = a.AdisyonId
                    INNER JOIN MenuUrunleri m ON k.MenuUrunId = m.MenuUrunId
                    WHERE k.IptalEdildi = 0
                      AND CAST(a.AcilisZamani AS DATE) >= @baslangic
                      AND CAST(a.AcilisZamani AS DATE) <= @bitis
                    GROUP BY m.MenuKodu, m.Ad
                    ORDER BY ToplamAdet DESC", baglanti);

                komut.Parameters.AddWithValue("@adet", adet);
                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add((
                        okuyucu.GetString(0),
                        okuyucu.GetString(1),
                        okuyucu.GetInt32(2),
                        okuyucu.GetDecimal(3)
                    ));
                }
            }

            return liste;
        }
        public (decimal Ciro, decimal MalzemeMaliyeti, int AdisyonSayisi, int MusteriSayisi) CiroVeMaliyet(DateTime baslangic, DateTime bitis)
        {
            decimal ciro = 0;
            decimal maliyet = 0;
            int adisyon = 0;
            int musteri = 0;

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var ciroKomut = new SqlCommand(@"
            SELECT
                ISNULL(SUM(ToplamTutar), 0),
                COUNT(*),
                ISNULL(SUM(KisiSayisi), 0)
            FROM Adisyonlar
            WHERE CAST(AcilisZamani AS DATE) >= @baslangic
              AND CAST(AcilisZamani AS DATE) <= @bitis
              AND Durum = 1", baglanti);

                ciroKomut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                ciroKomut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = ciroKomut.ExecuteReader();

                if (okuyucu.Read())
                {
                    ciro = okuyucu.GetDecimal(0);
                    adisyon = okuyucu.GetInt32(1);
                    musteri = okuyucu.GetInt32(2);
                }

                okuyucu.Close();

                var maliyetKomut = new SqlCommand(@"
            SELECT ISNULL(SUM(k.Adet * rm.PorsiyonMaliyeti), 0)
            FROM AdisyonKalemleri k
            INNER JOIN Adisyonlar a ON k.AdisyonId = a.AdisyonId
            INNER JOIN (
                SELECT r.MenuUrunId, SUM(r.Miktar * ISNULL(u.BirimFiyat, 0)) AS PorsiyonMaliyeti
                FROM Receteler r
                INNER JOIN Urunler u ON r.UrunId = u.UrunId
                GROUP BY r.MenuUrunId
            ) rm ON k.MenuUrunId = rm.MenuUrunId
            WHERE k.IptalEdildi = 0
              AND a.Durum = 1
              AND CAST(a.AcilisZamani AS DATE) >= @baslangic
              AND CAST(a.AcilisZamani AS DATE) <= @bitis", baglanti);

                maliyetKomut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                maliyetKomut.Parameters.AddWithValue("@bitis", bitis.Date);

                maliyet = (decimal)maliyetKomut.ExecuteScalar();
            }

            return (ciro, maliyet, adisyon, musteri);
        }

        public List<(DateTime Tarih, decimal Ciro, int AdisyonSayisi)> GunlukCiroTrendi(DateTime baslangic, DateTime bitis)
        {
            var liste = new List<(DateTime, decimal, int)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
            SELECT
                CAST(AcilisZamani AS DATE) AS Gun,
                ISNULL(SUM(ToplamTutar), 0),
                COUNT(*)
            FROM Adisyonlar
            WHERE CAST(AcilisZamani AS DATE) >= @baslangic
              AND CAST(AcilisZamani AS DATE) <= @bitis
              AND Durum = 1
            GROUP BY CAST(AcilisZamani AS DATE)
            ORDER BY Gun", baglanti);

                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add((okuyucu.GetDateTime(0), okuyucu.GetDecimal(1), okuyucu.GetInt32(2)));
                }
            }

            return liste;
        }
    }
}