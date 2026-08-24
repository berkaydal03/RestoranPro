using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class MenuDeposu
    {
        private string baglantiMetni;

        public MenuDeposu(RestoranAPI.Altyapi.VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        private string MenuSorgusu()
        {
            return @"
                SELECT
                    m.MenuUrunId, m.MenuKodu, m.Ad, m.Kategori, m.SatisFiyati,
                    m.Aciklama, m.HazirlamaSuresi, m.Aktiflik,
                    ISNULL(h.Maliyet, 0) AS Maliyet,
                    ISNULL(h.MalzemeSayisi, 0) AS MalzemeSayisi,
                    ISNULL(h.EksikMalzeme, 0) AS EksikMalzeme
                FROM MenuUrunleri m
                LEFT JOIN (
                    SELECT
                        r.MenuUrunId,
                        SUM(r.Miktar * ISNULL(u.BirimFiyat, 0)) AS Maliyet,
                        COUNT(*) AS MalzemeSayisi,
                        SUM(CASE WHEN u.MevcutMiktar < r.Miktar THEN 1 ELSE 0 END) AS EksikMalzeme
                    FROM Receteler r
                    INNER JOIN Urunler u ON r.UrunId = u.UrunId
                    GROUP BY r.MenuUrunId
                ) h ON m.MenuUrunId = h.MenuUrunId";
        }

        private MenuUrun MenuOku(SqlDataReader okuyucu)
        {
            var menu = new MenuUrun();
            menu.MenuUrunId = okuyucu.GetInt32(0);
            menu.MenuKodu = okuyucu.GetString(1);
            menu.Ad = okuyucu.GetString(2);
            menu.Kategori = (MenuKategorisi)okuyucu.GetInt32(3);
            menu.SatisFiyati = okuyucu.GetDecimal(4);
            menu.Aciklama = okuyucu.IsDBNull(5) ? null : okuyucu.GetString(5);
            menu.HazirlamaSuresi = okuyucu.IsDBNull(6) ? null : okuyucu.GetInt32(6);
            menu.Aktiflik = okuyucu.GetBoolean(7);
            menu.Maliyet = okuyucu.GetDecimal(8);
            menu.MalzemeSayisi = okuyucu.GetInt32(9);
            menu.StokYeterli = okuyucu.GetInt32(10) == 0;

            if (menu.SatisFiyati > 0 && menu.Maliyet > 0)
            {
                menu.KarMarji = Math.Round(((menu.SatisFiyati - menu.Maliyet) / menu.SatisFiyati) * 100, 1);
            }
            else
            {
                menu.KarMarji = 0;
            }

            return menu;
        }

        public (List<MenuUrun> Kayitlar, int ToplamAdet) SayfaliGetir(MenuKategorisi? kategori, string arama, int sayfa, int sayfaBoyutu)
        {
            var liste = new List<MenuUrun>();
            int toplam = 0;

            var sartlar = new List<string>();

            if (kategori.HasValue)
            {
                sartlar.Add("m.Kategori = @kategori");
            }
            if (!string.IsNullOrWhiteSpace(arama))
            {
                sartlar.Add("(m.Ad LIKE @arama OR m.MenuKodu LIKE @arama)");
            }

            string nerede = sartlar.Count > 0 ? " WHERE " + string.Join(" AND ", sartlar) : "";

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var sayimKomut = new SqlCommand(
                    "SELECT COUNT(*) FROM MenuUrunleri m" + nerede, baglanti);
                ParametreEkle(sayimKomut, kategori, arama);
                toplam = (int)sayimKomut.ExecuteScalar();

                var komut = new SqlCommand(MenuSorgusu() + nerede + @"
                    ORDER BY m.Kategori, m.Ad
                    OFFSET @atlanacak ROWS
                    FETCH NEXT @boyut ROWS ONLY", baglanti);

                ParametreEkle(komut, kategori, arama);
                komut.Parameters.AddWithValue("@atlanacak", (sayfa - 1) * sayfaBoyutu);
                komut.Parameters.AddWithValue("@boyut", sayfaBoyutu);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add(MenuOku(okuyucu));
                }
            }

            return (liste, toplam);
        }

        private void ParametreEkle(SqlCommand komut, MenuKategorisi? kategori, string arama)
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

        public MenuUrun KodlaBul(string menuKodu)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(MenuSorgusu() + " WHERE m.MenuKodu = @kod", baglanti);
                komut.Parameters.AddWithValue("@kod", menuKodu);

                var okuyucu = komut.ExecuteReader();

                if (okuyucu.Read())
                {
                    return MenuOku(okuyucu);
                }
            }

            return null;
        }

        public bool KodVarMi(string menuKodu)
        {
            return KodlaBul(menuKodu) != null;
        }

        public void MenuEkle(MenuUrun menu)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"INSERT INTO MenuUrunleri
                    (MenuKodu, Ad, Kategori, SatisFiyati, Aciklama, HazirlamaSuresi, Aktiflik)
                    VALUES (@kod, @ad, @kategori, @fiyat, @aciklama, @sure, 1)", baglanti);

                komut.Parameters.AddWithValue("@kod", menu.MenuKodu);
                komut.Parameters.AddWithValue("@ad", menu.Ad);
                komut.Parameters.AddWithValue("@kategori", (int)menu.Kategori);
                komut.Parameters.AddWithValue("@fiyat", menu.SatisFiyati);
                komut.Parameters.AddWithValue("@aciklama", (object)menu.Aciklama ?? DBNull.Value);
                komut.Parameters.AddWithValue("@sure", (object)menu.HazirlamaSuresi ?? DBNull.Value);

                komut.ExecuteNonQuery();
            }
        }

        public void MenuGuncelle(string menuKodu, MenuUrunGuncelleIstek istek)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"UPDATE MenuUrunleri SET
                    Ad = @ad, Kategori = @kategori, SatisFiyati = @fiyat,
                    Aciklama = @aciklama, HazirlamaSuresi = @sure, Aktiflik = @aktiflik
                    WHERE MenuKodu = @kod", baglanti);

                komut.Parameters.AddWithValue("@kod", menuKodu);
                komut.Parameters.AddWithValue("@ad", istek.Ad);
                komut.Parameters.AddWithValue("@kategori", (int)istek.Kategori);
                komut.Parameters.AddWithValue("@fiyat", istek.SatisFiyati);
                komut.Parameters.AddWithValue("@aciklama", (object)istek.Aciklama ?? DBNull.Value);
                komut.Parameters.AddWithValue("@sure", (object)istek.HazirlamaSuresi ?? DBNull.Value);
                komut.Parameters.AddWithValue("@aktiflik", istek.Aktiflik);

                komut.ExecuteNonQuery();
            }
        }

        public List<ReceteSatiri> ReceteGetir(string menuKodu)
        {
            var liste = new List<ReceteSatiri>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT r.ReceteId, r.MenuUrunId, r.UrunId, u.UrunKodu, u.UrunAdi,
                           u.Birim, r.Miktar, u.BirimFiyat, u.MevcutMiktar
                    FROM Receteler r
                    INNER JOIN MenuUrunleri m ON r.MenuUrunId = m.MenuUrunId
                    INNER JOIN Urunler u ON r.UrunId = u.UrunId
                    WHERE m.MenuKodu = @kod
                    ORDER BY u.UrunAdi", baglanti);

                komut.Parameters.AddWithValue("@kod", menuKodu);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var satir = new ReceteSatiri();
                    satir.ReceteId = okuyucu.GetInt32(0);
                    satir.MenuUrunId = okuyucu.GetInt32(1);
                    satir.UrunId = okuyucu.GetInt32(2);
                    satir.UrunKodu = okuyucu.GetString(3);
                    satir.UrunAdi = okuyucu.GetString(4);
                    satir.Birim = ((Birim)okuyucu.GetInt32(5)).ToString();
                    satir.Miktar = okuyucu.GetDecimal(6);
                    satir.BirimFiyat = okuyucu.IsDBNull(7) ? null : okuyucu.GetDecimal(7);
                    satir.MevcutStok = okuyucu.GetDecimal(8);
                    satir.SatirMaliyeti = satir.Miktar * (satir.BirimFiyat ?? 0);
                    liste.Add(satir);
                }
            }

            return liste;
        }

        public void ReceteKaydet(string menuKodu, List<ReceteMalzemeIstek> malzemeler)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                using (var islem = baglanti.BeginTransaction())
                {
                    try
                    {
                        var idKomut = new SqlCommand(
                            "SELECT MenuUrunId FROM MenuUrunleri WHERE MenuKodu = @kod", baglanti, islem);
                        idKomut.Parameters.AddWithValue("@kod", menuKodu);

                        object idSonuc = idKomut.ExecuteScalar();

                        if (idSonuc == null)
                        {
                            islem.Rollback();
                            throw new InvalidOperationException("Menü ürünü bulunamadı.");
                        }

                        int menuUrunId = (int)idSonuc;

                        var silKomut = new SqlCommand(
                            "DELETE FROM Receteler WHERE MenuUrunId = @id", baglanti, islem);
                        silKomut.Parameters.AddWithValue("@id", menuUrunId);
                        silKomut.ExecuteNonQuery();

                        foreach (var malzeme in malzemeler)
                        {
                            var urunIdKomut = new SqlCommand(
                                "SELECT UrunId FROM Urunler WHERE UrunKodu = @urunKod", baglanti, islem);
                            urunIdKomut.Parameters.AddWithValue("@urunKod", malzeme.UrunKodu);

                            object urunIdSonuc = urunIdKomut.ExecuteScalar();

                            if (urunIdSonuc == null)
                            {
                                islem.Rollback();
                                throw new InvalidOperationException(
                                    malzeme.UrunKodu + " kodlu stok ürünü bulunamadı.");
                            }

                            var ekleKomut = new SqlCommand(
                                "INSERT INTO Receteler (MenuUrunId, UrunId, Miktar) VALUES (@menuId, @urunId, @miktar)",
                                baglanti, islem);
                            ekleKomut.Parameters.AddWithValue("@menuId", menuUrunId);
                            ekleKomut.Parameters.AddWithValue("@urunId", (int)urunIdSonuc);
                            ekleKomut.Parameters.AddWithValue("@miktar", malzeme.Miktar);

                            ekleKomut.ExecuteNonQuery();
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

        public List<(string UrunKodu, string UrunAdi, string Birim, decimal GerekliMiktar, decimal MevcutMiktar)> UretimIhtiyaci(string menuKodu, int porsiyon)
        {
            var liste = new List<(string, string, string, decimal, decimal)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT u.UrunKodu, u.UrunAdi, u.Birim,
                           r.Miktar * @porsiyon AS Gerekli,
                           u.MevcutMiktar
                    FROM Receteler r
                    INNER JOIN MenuUrunleri m ON r.MenuUrunId = m.MenuUrunId
                    INNER JOIN Urunler u ON r.UrunId = u.UrunId
                    WHERE m.MenuKodu = @kod
                    ORDER BY u.UrunAdi", baglanti);

                komut.Parameters.AddWithValue("@kod", menuKodu);
                komut.Parameters.AddWithValue("@porsiyon", porsiyon);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add((
                        okuyucu.GetString(0),
                        okuyucu.GetString(1),
                        ((Birim)okuyucu.GetInt32(2)).ToString(),
                        okuyucu.GetDecimal(3),
                        okuyucu.GetDecimal(4)
                    ));
                }
            }

            return liste;
        }

        public int MaksimumUretilebilir(string menuKodu)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT MIN(FLOOR(u.MevcutMiktar / NULLIF(r.Miktar, 0)))
                    FROM Receteler r
                    INNER JOIN MenuUrunleri m ON r.MenuUrunId = m.MenuUrunId
                    INNER JOIN Urunler u ON r.UrunId = u.UrunId
                    WHERE m.MenuKodu = @kod", baglanti);

                komut.Parameters.AddWithValue("@kod", menuKodu);

                object sonuc = komut.ExecuteScalar();

                if (sonuc == null || sonuc == DBNull.Value)
                {
                    return 0;
                }

                return Convert.ToInt32(sonuc);
            }
        }
        public List<(string UrunKodu, string UrunAdi, string Birim, decimal GerekliMiktar, decimal MevcutMiktar, decimal? BirimFiyat)> TopluUretimIhtiyaci(Dictionary<string, int> plan)
        {
            var liste = new List<(string, string, string, decimal, decimal, decimal?)>();

            if (plan == null || plan.Count == 0)
            {
                return liste;
            }

            var kodListesi = new List<string>(plan.Keys);
            var parametreAdlari = new List<string>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var caseIfadeleri = new List<string>();

                for (int i = 0; i < kodListesi.Count; i++)
                {
                    caseIfadeleri.Add("WHEN m.MenuKodu = @kod" + i + " THEN @adet" + i);
                    parametreAdlari.Add("@kod" + i);
                }

                string sorgu = @"
            SELECT
                u.UrunKodu, u.UrunAdi, u.Birim,
                SUM(r.Miktar * CASE " + string.Join(" ", caseIfadeleri) + @" ELSE 0 END) AS Gerekli,
                MAX(u.MevcutMiktar) AS Mevcut,
                MAX(u.BirimFiyat) AS Fiyat
            FROM Receteler r
            INNER JOIN MenuUrunleri m ON r.MenuUrunId = m.MenuUrunId
            INNER JOIN Urunler u ON r.UrunId = u.UrunId
            WHERE m.MenuKodu IN (" + string.Join(", ", parametreAdlari) + @")
            GROUP BY u.UrunKodu, u.UrunAdi, u.Birim
            ORDER BY u.UrunAdi";

                var komut = new SqlCommand(sorgu, baglanti);

                for (int i = 0; i < kodListesi.Count; i++)
                {
                    komut.Parameters.AddWithValue("@kod" + i, kodListesi[i]);
                    komut.Parameters.AddWithValue("@adet" + i, plan[kodListesi[i]]);
                }

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    liste.Add((
                        okuyucu.GetString(0),
                        okuyucu.GetString(1),
                        ((Birim)okuyucu.GetInt32(2)).ToString(),
                        okuyucu.GetDecimal(3),
                        okuyucu.GetDecimal(4),
                        okuyucu.IsDBNull(5) ? null : okuyucu.GetDecimal(5)
                    ));
                }
            }

            return liste;
        }
    }
}