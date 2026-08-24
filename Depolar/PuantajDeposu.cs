using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using RestoranAPI.Models;

namespace RestoranAPI.Depolar
{
    public class PuantajDeposu
    {
        private string baglantiMetni;

        public PuantajDeposu(RestoranAPI.Altyapi.VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        private DateTime HaftaninPazartesi(DateTime tarih)
        {
            int fark = (int)tarih.DayOfWeek - (int)DayOfWeek.Monday;

            if (fark < 0)
            {
                fark = fark + 7;
            }

            return tarih.Date.AddDays(-fark);
        }

        private string GunSutunu(DateTime tarih)
        {
            int gun = (int)tarih.DayOfWeek;

            if (gun == 0)
            {
                return "Pazar";
            }

            string[] sutunlar = { "", "Pazartesi", "Sali", "Carsamba", "Persembe", "Cuma", "Cumartesi" };
            return sutunlar[gun];
        }

        public string PlanliVardiyaGetir(string personelNo, DateTime tarih)
        {
            DateTime hafta = HaftaninPazartesi(tarih);
            string sutun = GunSutunu(tarih);

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(
                    "SELECT " + sutun + " FROM HaftalikProgram WHERE PersonelNo = @no AND HaftaBaslangic = @hafta",
                    baglanti);

                komut.Parameters.AddWithValue("@no", personelNo);
                komut.Parameters.AddWithValue("@hafta", hafta);

                object sonuc = komut.ExecuteScalar();

                if (sonuc == null || sonuc == DBNull.Value)
                {
                    return null;
                }

                return sonuc.ToString();
            }
        }

        public List<PuantajKaydi> GunlukListe(DateTime tarih)
        {
            var liste = new List<PuantajKaydi>();
            DateTime hafta = HaftaninPazartesi(tarih);
            string sutun = GunSutunu(tarih);

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT
                        p.PersonelNo, p.AdSoyad, p.Gorev,
                        pu.PuantajId, pu.GirisZamani, pu.CikisZamani, pu.Aciklama, pu.KaydedenKullanici,
                        hp." + sutun + @" AS PlanliVardiya
                    FROM Personeller p
                    LEFT JOIN Puantaj pu ON p.PersonelNo = pu.PersonelNo AND pu.Tarih = @tarih
                    LEFT JOIN HaftalikProgram hp ON p.PersonelNo = hp.PersonelNo AND hp.HaftaBaslangic = @hafta
                    WHERE p.CalismaDurumu = 1
                    ORDER BY p.AdSoyad", baglanti);

                komut.Parameters.AddWithValue("@tarih", tarih.Date);
                komut.Parameters.AddWithValue("@hafta", hafta);

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var k = new PuantajKaydi();
                    k.PersonelNo = okuyucu.GetString(0);
                    k.AdSoyad = okuyucu.GetString(1);
                    k.Gorev = ((Gorev)okuyucu.GetInt32(2)).ToString();
                    k.PuantajId = okuyucu.IsDBNull(3) ? 0 : okuyucu.GetInt32(3);
                    k.GirisZamani = okuyucu.IsDBNull(4) ? null : okuyucu.GetDateTime(4);
                    k.CikisZamani = okuyucu.IsDBNull(5) ? null : okuyucu.GetDateTime(5);
                    k.Aciklama = okuyucu.IsDBNull(6) ? null : okuyucu.GetString(6);
                    k.KaydedenKullanici = okuyucu.IsDBNull(7) ? null : okuyucu.GetString(7);
                    k.PlanlananVardiya = okuyucu.IsDBNull(8) ? null : okuyucu.GetString(8);
                    k.Tarih = tarih.Date;

                    HesaplariDoldur(k);
                    liste.Add(k);
                }
            }

            return liste;
        }

        private void HesaplariDoldur(PuantajKaydi k)
        {
            if (k.GirisZamani.HasValue && k.CikisZamani.HasValue)
            {
                k.CalisilanSaat = Math.Round(
                    (decimal)(k.CikisZamani.Value - k.GirisZamani.Value).TotalHours, 2);
            }
            else
            {
                k.CalisilanSaat = 0;
            }

            bool izinli = k.PlanlananVardiya == "İzinli";
            bool planVar = !string.IsNullOrWhiteSpace(k.PlanlananVardiya)
                           && k.PlanlananVardiya != "Seçiniz"
                           && !izinli;

            k.PlanlananSaat = planVar ? 8 : 0;
            k.FarkSaat = Math.Round(k.CalisilanSaat - k.PlanlananSaat, 2);

            if (planVar && k.GirisZamani.HasValue)
            {
                DateTime beklenenGiris = PlanliBaslangic(k.Tarih, k.PlanlananVardiya);
                int gecikme = (int)(k.GirisZamani.Value - beklenenGiris).TotalMinutes;
                k.GecKalmaDakika = gecikme > 0 ? gecikme : 0;
            }
            else
            {
                k.GecKalmaDakika = 0;
            }

            if (izinli)
            {
                k.Durum = k.GirisZamani.HasValue ? "İzinde Çalıştı" : "İzinli";
            }
            else if (!planVar)
            {
                k.Durum = k.GirisZamani.HasValue ? "Plansız Çalıştı" : "Plan Yok";
            }
            else if (!k.GirisZamani.HasValue)
            {
                k.Durum = "Gelmedi";
            }
            else if (!k.CikisZamani.HasValue)
            {
                k.Durum = "Çalışıyor";
            }
            else if (k.GecKalmaDakika > 15)
            {
                k.Durum = "Geç Geldi";
            }
            else
            {
                k.Durum = "Tamamlandı";
            }
        }

        private DateTime PlanliBaslangic(DateTime tarih, string vardiya)
        {
            if (vardiya != null && vardiya.StartsWith("16:00"))
            {
                return tarih.Date.AddHours(16);
            }

            return tarih.Date.AddHours(8);
        }

        public void GirisYap(string personelNo, DateTime tarih, string planliVardiya, string aciklama, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var kontrolKomut = new SqlCommand(
                    "SELECT GirisZamani FROM Puantaj WHERE PersonelNo = @no AND Tarih = @tarih", baglanti);
                kontrolKomut.Parameters.AddWithValue("@no", personelNo);
                kontrolKomut.Parameters.AddWithValue("@tarih", tarih.Date);

                var okuyucu = kontrolKomut.ExecuteReader();
                bool kayitVar = okuyucu.Read();
                bool girisVar = kayitVar && !okuyucu.IsDBNull(0);
                okuyucu.Close();

                if (girisVar)
                {
                    throw new InvalidOperationException("Bu personelin bugün giriş kaydı zaten var.");
                }

                if (kayitVar)
                {
                    var guncelleKomut = new SqlCommand(
                        "UPDATE Puantaj SET GirisZamani = GETDATE(), PlanlananVardiya = @plan, KaydedenKullanici = @kullanici WHERE PersonelNo = @no AND Tarih = @tarih",
                        baglanti);
                    guncelleKomut.Parameters.AddWithValue("@no", personelNo);
                    guncelleKomut.Parameters.AddWithValue("@tarih", tarih.Date);
                    guncelleKomut.Parameters.AddWithValue("@plan", (object)planliVardiya ?? DBNull.Value);
                    guncelleKomut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);
                    guncelleKomut.ExecuteNonQuery();
                    return;
                }

                var ekleKomut = new SqlCommand(@"INSERT INTO Puantaj
                    (PersonelNo, Tarih, GirisZamani, PlanlananVardiya, Aciklama, KaydedenKullanici)
                    VALUES (@no, @tarih, GETDATE(), @plan, @aciklama, @kullanici)", baglanti);

                ekleKomut.Parameters.AddWithValue("@no", personelNo);
                ekleKomut.Parameters.AddWithValue("@tarih", tarih.Date);
                ekleKomut.Parameters.AddWithValue("@plan", (object)planliVardiya ?? DBNull.Value);
                ekleKomut.Parameters.AddWithValue("@aciklama", (object)aciklama ?? DBNull.Value);
                ekleKomut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);

                ekleKomut.ExecuteNonQuery();
            }
        }

        public void CikisYap(string personelNo, DateTime tarih, string kullaniciAdi)
        {
            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var kontrolKomut = new SqlCommand(
                    "SELECT GirisZamani, CikisZamani FROM Puantaj WHERE PersonelNo = @no AND Tarih = @tarih", baglanti);
                kontrolKomut.Parameters.AddWithValue("@no", personelNo);
                kontrolKomut.Parameters.AddWithValue("@tarih", tarih.Date);

                var okuyucu = kontrolKomut.ExecuteReader();

                if (!okuyucu.Read())
                {
                    okuyucu.Close();
                    throw new InvalidOperationException("Önce giriş kaydı oluşturulmalı.");
                }

                bool girisVar = !okuyucu.IsDBNull(0);
                bool cikisVar = !okuyucu.IsDBNull(1);
                okuyucu.Close();

                if (!girisVar)
                {
                    throw new InvalidOperationException("Önce giriş kaydı oluşturulmalı.");
                }

                if (cikisVar)
                {
                    throw new InvalidOperationException("Bu personelin çıkış kaydı zaten var.");
                }

                var komut = new SqlCommand(
                    "UPDATE Puantaj SET CikisZamani = GETDATE(), KaydedenKullanici = @kullanici WHERE PersonelNo = @no AND Tarih = @tarih",
                    baglanti);
                komut.Parameters.AddWithValue("@no", personelNo);
                komut.Parameters.AddWithValue("@tarih", tarih.Date);
                komut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);
                komut.ExecuteNonQuery();
            }
        }

        public void ElleKaydet(string personelNo, DateTime tarih, DateTime? giris, DateTime? cikis, string planliVardiya, string aciklama, string kullaniciAdi)
        {
            if (giris.HasValue && cikis.HasValue && cikis.Value <= giris.Value)
            {
                throw new InvalidOperationException("Çıkış saati giriş saatinden sonra olmalıdır.");
            }

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    IF EXISTS (SELECT 1 FROM Puantaj WHERE PersonelNo = @no AND Tarih = @tarih)
                        UPDATE Puantaj SET GirisZamani = @giris, CikisZamani = @cikis,
                                           PlanlananVardiya = @plan, Aciklama = @aciklama,
                                           KaydedenKullanici = @kullanici
                        WHERE PersonelNo = @no AND Tarih = @tarih
                    ELSE
                        INSERT INTO Puantaj (PersonelNo, Tarih, GirisZamani, CikisZamani, PlanlananVardiya, Aciklama, KaydedenKullanici)
                        VALUES (@no, @tarih, @giris, @cikis, @plan, @aciklama, @kullanici)", baglanti);

                komut.Parameters.AddWithValue("@no", personelNo);
                komut.Parameters.AddWithValue("@tarih", tarih.Date);
                komut.Parameters.AddWithValue("@giris", (object)giris ?? DBNull.Value);
                komut.Parameters.AddWithValue("@cikis", (object)cikis ?? DBNull.Value);
                komut.Parameters.AddWithValue("@plan", (object)planliVardiya ?? DBNull.Value);
                komut.Parameters.AddWithValue("@aciklama", (object)aciklama ?? DBNull.Value);
                komut.Parameters.AddWithValue("@kullanici", (object)kullaniciAdi ?? DBNull.Value);

                komut.ExecuteNonQuery();
            }
        }

        public List<PuantajKaydi> DonemRaporu(DateTime baslangic, DateTime bitis, string personelNo)
        {
            var liste = new List<PuantajKaydi>();

            string personelSarti = string.IsNullOrWhiteSpace(personelNo)
                ? ""
                : " AND pu.PersonelNo = @personelNo";

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var komut = new SqlCommand(@"
                    SELECT pu.PuantajId, pu.PersonelNo, p.AdSoyad, p.Gorev, pu.Tarih,
                           pu.GirisZamani, pu.CikisZamani, pu.PlanlananVardiya, pu.Aciklama
                    FROM Puantaj pu
                    INNER JOIN Personeller p ON pu.PersonelNo = p.PersonelNo
                    WHERE pu.Tarih >= @baslangic AND pu.Tarih <= @bitis" + personelSarti + @"
                    ORDER BY pu.Tarih DESC, p.AdSoyad", baglanti);

                komut.Parameters.AddWithValue("@baslangic", baslangic.Date);
                komut.Parameters.AddWithValue("@bitis", bitis.Date);

                if (!string.IsNullOrWhiteSpace(personelNo))
                {
                    komut.Parameters.AddWithValue("@personelNo", personelNo);
                }

                var okuyucu = komut.ExecuteReader();

                while (okuyucu.Read())
                {
                    var k = new PuantajKaydi();
                    k.PuantajId = okuyucu.GetInt32(0);
                    k.PersonelNo = okuyucu.GetString(1);
                    k.AdSoyad = okuyucu.GetString(2);
                    k.Gorev = ((Gorev)okuyucu.GetInt32(3)).ToString();
                    k.Tarih = okuyucu.GetDateTime(4);
                    k.GirisZamani = okuyucu.IsDBNull(5) ? null : okuyucu.GetDateTime(5);
                    k.CikisZamani = okuyucu.IsDBNull(6) ? null : okuyucu.GetDateTime(6);
                    k.PlanlananVardiya = okuyucu.IsDBNull(7) ? null : okuyucu.GetString(7);
                    k.Aciklama = okuyucu.IsDBNull(8) ? null : okuyucu.GetString(8);

                    HesaplariDoldur(k);
                    liste.Add(k);
                }
            }

            return liste;
        }

        public List<(string PersonelNo, string AdSoyad, string Gorev, int CalisilanGun, decimal ToplamSaat, decimal PlanlananSaat, int GecKalmaSayisi, int GelmemeSayisi)> OzetRapor(DateTime baslangic, DateTime bitis)
        {
            var kayitlar = DonemRaporu(baslangic, bitis, null);
            var gruplar = new Dictionary<string, (string Ad, string Gorev, int Gun, decimal Saat, decimal Plan, int Gec, int Gelmedi)>();

            foreach (var k in kayitlar)
            {
                if (!gruplar.ContainsKey(k.PersonelNo))
                {
                    gruplar.Add(k.PersonelNo, (k.AdSoyad, k.Gorev, 0, 0, 0, 0, 0));
                }

                var mevcut = gruplar[k.PersonelNo];

                int gun = mevcut.Gun;
                decimal saat = mevcut.Saat + k.CalisilanSaat;
                decimal plan = mevcut.Plan + k.PlanlananSaat;
                int gec = mevcut.Gec;
                int gelmedi = mevcut.Gelmedi;

                if (k.GirisZamani.HasValue)
                {
                    gun = gun + 1;
                }

                if (k.GecKalmaDakika > 15)
                {
                    gec = gec + 1;
                }

                if (k.Durum == "Gelmedi")
                {
                    gelmedi = gelmedi + 1;
                }

                gruplar[k.PersonelNo] = (mevcut.Ad, mevcut.Gorev, gun, saat, plan, gec, gelmedi);
            }

            var sonuc = new List<(string, string, string, int, decimal, decimal, int, int)>();

            foreach (var g in gruplar)
            {
                sonuc.Add((
                    g.Key,
                    g.Value.Ad,
                    g.Value.Gorev,
                    g.Value.Gun,
                    Math.Round(g.Value.Saat, 2),
                    g.Value.Plan,
                    g.Value.Gec,
                    g.Value.Gelmedi
                ));
            }

            return sonuc;
        }
        /// <summary>
        /// Dönem bordrosunu tek bir ücret tipi için hesaplar. Günlük ve aylık
        /// ücretliler ayrı hesaplanır, ayrı aktarılır; bu yüzden çağıran taraf
        /// hangi grubu istediğini belirtmek zorundadır.
        ///
        /// Günlük ücretlilerde hak ediş puantajdan gelir (çalışılan gün x yevmiye),
        /// dolayısıyla dönemde kaydı olmayan personel listede yer almaz.
        ///
        /// Aylık ücretlilerde maaş devama bağlı olmadığı için liste puantajdan
        /// değil, aktif personel kayıtlarından üretilir. Puantaj verisi yalnızca
        /// devam bilgisi (gün / saat) göstermek için eklenir.
        /// </summary>
        public List<(string PersonelNo, string AdSoyad, string Gorev, string UcretTipi, decimal UcretTutari, decimal GunlukKarsilik, int CalisilanGun, decimal ToplamSaat, decimal HakEdis)> BordroHesapla(DateTime baslangic, DateTime bitis, UcretTipi ucretTipi)
        {
            var sonuc = new List<(string, string, string, string, decimal, decimal, int, decimal, decimal)>();
            var personeller = new Dictionary<string, (string AdSoyad, string Gorev, bool Calisiyor, int Tip, decimal Tutar)>();

            using (var baglanti = new SqlConnection(baglantiMetni))
            {
                baglanti.Open();

                var ucretKomut = new SqlCommand(
                    "SELECT PersonelNo, AdSoyad, Gorev, CalismaDurumu, UcretTipi, UcretTutari FROM Personeller", baglanti);

                var okuyucu = ucretKomut.ExecuteReader();

                while (okuyucu.Read())
                {
                    personeller.Add(okuyucu.GetString(0), (
                        okuyucu.GetString(1),
                        ((Gorev)okuyucu.GetInt32(2)).ToString(),
                        okuyucu.GetBoolean(3),
                        okuyucu.GetInt32(4),
                        okuyucu.GetDecimal(5)
                    ));
                }
            }

            var devam = new Dictionary<string, (int Gun, decimal Saat)>();

            foreach (var o in OzetRapor(baslangic, bitis))
            {
                devam[o.PersonelNo] = (o.CalisilanGun, o.ToplamSaat);
            }

            if (ucretTipi == UcretTipi.Aylik)
            {
                int donemAySayisi = AySayisiHesapla(baslangic, bitis);

                foreach (var p in personeller)
                {
                    if (p.Value.Tip != (int)UcretTipi.Aylik || !p.Value.Calisiyor)
                    {
                        continue;
                    }

                    int gun = 0;
                    decimal saat = 0;

                    if (devam.ContainsKey(p.Key))
                    {
                        gun = devam[p.Key].Gun;
                        saat = devam[p.Key].Saat;
                    }

                    sonuc.Add((
                        p.Key,
                        p.Value.AdSoyad,
                        p.Value.Gorev,
                        "Aylık",
                        p.Value.Tutar,
                        0,
                        gun,
                        saat,
                        Math.Round(p.Value.Tutar * donemAySayisi, 2)
                    ));
                }

                return sonuc;
            }

            foreach (var d in devam)
            {
                if (!personeller.ContainsKey(d.Key))
                {
                    continue;
                }

                var p = personeller[d.Key];

                if (p.Tip != (int)UcretTipi.Gunluk)
                {
                    continue;
                }

                sonuc.Add((
                    d.Key,
                    p.AdSoyad,
                    p.Gorev,
                    "Günlük",
                    p.Tutar,
                    p.Tutar,
                    d.Value.Gun,
                    d.Value.Saat,
                    Math.Round(d.Value.Gun * p.Tutar, 2)
                ));
            }

            return sonuc;
        }
        private int AySayisiHesapla(DateTime baslangic, DateTime bitis)
        {
            int ay = ((bitis.Year - baslangic.Year) * 12) + bitis.Month - baslangic.Month;

            if (bitis.Day >= baslangic.Day)
            {
                ay = ay + 1;
            }

            if (ay < 1)
            {
                ay = 1;
            }

            return ay;
        }
    }
}