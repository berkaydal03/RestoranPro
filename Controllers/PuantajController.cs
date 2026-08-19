using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;
using RestoranAPI.Altyapi;
using System.Linq;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/puantaj")]
    [YetkiKontrol("Admin", "IK", "Muhasebe")]
    public class PuantajController : ControllerBase
    {
        private PuantajDeposu puantajDeposu;
        private PersonelDeposu personelDeposu;
        private AuditServisi audit;

        public PuantajController(PuantajDeposu gelenDepo, PersonelDeposu gelenPersonelDepo, AuditServisi gelenAudit)
        {
            puantajDeposu = gelenDepo;
            personelDeposu = gelenPersonelDepo;
            audit = gelenAudit;
        }

        private string AktifKullanici()
        {
            return HttpContext.Session.GetString("KullaniciAdi");
        }

        [HttpGet("gunluk")]
        public IActionResult Gunluk(DateTime? tarih)
        {
            DateTime secilen = tarih ?? DateTime.Now.Date;

            if (secilen.Year < 2000)
            {
                return BadRequest("Geçerli bir tarih seçmelisiniz.");
            }

            var liste = puantajDeposu.GunlukListe(secilen);

            int gelen = liste.Count(k => k.GirisZamani.HasValue);
            int gelmeyen = liste.Count(k => k.Durum == "Gelmedi");
            int calisan = liste.Count(k => k.Durum == "Çalışıyor");
            int gecKalan = liste.Count(k => k.GecKalmaDakika > 15);
            decimal toplamSaat = 0;

            foreach (var k in liste)
            {
                toplamSaat = toplamSaat + k.CalisilanSaat;
            }

            return Ok(new
            {
                tarih = secilen.ToString("yyyy-MM-dd"),
                toplamPersonel = liste.Count,
                gelenSayisi = gelen,
                gelmeyenSayisi = gelmeyen,
                calisanSayisi = calisan,
                gecKalanSayisi = gecKalan,
                toplamCalisilanSaat = Math.Round(toplamSaat, 2),
                kayitlar = liste
            });
        }

        [HttpPost("giris")]
        public IActionResult GirisYap(GirisIstekPuantaj istek)
        {
            if (string.IsNullOrWhiteSpace(istek.PersonelNo))
            {
                return BadRequest("Personel numarası boş olamaz.");
            }

            var personel = personelDeposu.NumaraylaBul(istek.PersonelNo);

            if (personel == null)
            {
                return NotFound("Personel bulunamadı.");
            }

            if (!personel.CalismaDurumu)
            {
                return BadRequest("Pasif personel için puantaj kaydı oluşturulamaz.");
            }

            DateTime tarih = istek.Tarih ?? DateTime.Now.Date;

            try
            {
                string plan = puantajDeposu.PlanliVardiyaGetir(istek.PersonelNo, tarih);

                puantajDeposu.GirisYap(istek.PersonelNo, tarih, plan, istek.Aciklama, AktifKullanici());

                audit.Yaz("Ekleme", "Puantaj", istek.PersonelNo,
                    personel.AdSoyad + " giriş yaptı · " + tarih.ToString("dd.MM.yyyy") +
                    (string.IsNullOrWhiteSpace(plan) ? "" : " · Plan: " + plan));

                return Ok(new { mesaj = personel.AdSoyad + " giriş kaydı oluşturuldu." });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpPost("cikis")]
        public IActionResult CikisYap(GirisIstekPuantaj istek)
        {
            if (string.IsNullOrWhiteSpace(istek.PersonelNo))
            {
                return BadRequest("Personel numarası boş olamaz.");
            }

            var personel = personelDeposu.NumaraylaBul(istek.PersonelNo);

            if (personel == null)
            {
                return NotFound("Personel bulunamadı.");
            }

            DateTime tarih = istek.Tarih ?? DateTime.Now.Date;

            try
            {
                puantajDeposu.CikisYap(istek.PersonelNo, tarih, AktifKullanici());

                audit.Yaz("Guncelleme", "Puantaj", istek.PersonelNo,
                    personel.AdSoyad + " çıkış yaptı · " + tarih.ToString("dd.MM.yyyy"));

                return Ok(new { mesaj = personel.AdSoyad + " çıkış kaydı oluşturuldu." });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpPut("elle")]
        public IActionResult ElleKaydet(ElleKayitIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.PersonelNo))
            {
                return BadRequest("Personel numarası boş olamaz.");
            }

            if (istek.Tarih == default || istek.Tarih.Year < 2000)
            {
                return BadRequest("Geçerli bir tarih seçmelisiniz.");
            }

            var personel = personelDeposu.NumaraylaBul(istek.PersonelNo);

            if (personel == null)
            {
                return NotFound("Personel bulunamadı.");
            }

            DateTime? giris = SaatCevir(istek.Tarih, istek.GirisSaati);
            DateTime? cikis = SaatCevir(istek.Tarih, istek.CikisSaati);

            if (!string.IsNullOrWhiteSpace(istek.GirisSaati) && giris == null)
            {
                return BadRequest("Giriş saati geçersiz. Örnek: 08:30");
            }

            if (!string.IsNullOrWhiteSpace(istek.CikisSaati) && cikis == null)
            {
                return BadRequest("Çıkış saati geçersiz. Örnek: 17:00");
            }

            try
            {
                string plan = puantajDeposu.PlanliVardiyaGetir(istek.PersonelNo, istek.Tarih);

                puantajDeposu.ElleKaydet(istek.PersonelNo, istek.Tarih, giris, cikis, plan, istek.Aciklama, AktifKullanici());

                audit.Yaz("Guncelleme", "Puantaj", istek.PersonelNo,
                    personel.AdSoyad + " · " + istek.Tarih.ToString("dd.MM.yyyy") +
                    " · Giriş: " + (istek.GirisSaati ?? "-") + " · Çıkış: " + (istek.CikisSaati ?? "-") +
                    " (elle düzenlendi)");

                return Ok(new { mesaj = "Puantaj kaydı güncellendi." });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        private DateTime? SaatCevir(DateTime tarih, string saatMetni)
        {
            if (string.IsNullOrWhiteSpace(saatMetni))
            {
                return null;
            }

            TimeSpan sonuc;

            if (!TimeSpan.TryParse(saatMetni, out sonuc))
            {
                return null;
            }

            return tarih.Date.Add(sonuc);
        }

        [HttpGet("rapor")]
        public IActionResult Rapor(DateTime baslangic, DateTime bitis, string? personelNo)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var ozet = puantajDeposu.OzetRapor(baslangic, bitis);

            return Ok(new
            {
                baslangic = baslangic.ToString("yyyy-MM-dd"),
                bitis = bitis.ToString("yyyy-MM-dd"),
                satirlar = ozet.Select(o => new
                {
                    personelNo = o.PersonelNo,
                    adSoyad = o.AdSoyad,
                    gorev = o.Gorev,
                    calisilanGun = o.CalisilanGun,
                    toplamSaat = o.ToplamSaat,
                    planlananSaat = o.PlanlananSaat,
                    farkSaat = Math.Round(o.ToplamSaat - o.PlanlananSaat, 2),
                    gecKalmaSayisi = o.GecKalmaSayisi,
                    gelmemeSayisi = o.GelmemeSayisi
                }).OrderByDescending(o => o.toplamSaat)
            });
        }

        [HttpGet("detay")]
        public IActionResult Detay(DateTime baslangic, DateTime bitis, string? personelNo)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            var liste = puantajDeposu.DonemRaporu(baslangic, bitis, personelNo);

            return Ok(liste);
        }
        [HttpGet("bordro")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult Bordro(DateTime baslangic, DateTime bitis)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var liste = puantajDeposu.BordroHesapla(baslangic, bitis);

            decimal toplam = 0;

            foreach (var b in liste)
            {
                toplam = toplam + b.HakEdis;
            }

            return Ok(new
            {
                baslangic = baslangic.ToString("yyyy-MM-dd"),
                bitis = bitis.ToString("yyyy-MM-dd"),
                toplamHakEdis = Math.Round(toplam, 2),
                personelSayisi = liste.Count,
                satirlar = liste.Select(b => new
                {
                    personelNo = b.PersonelNo,
                    adSoyad = b.AdSoyad,
                    gorev = b.Gorev,
                    ucretTipi = b.UcretTipi,
                    ucretTutari = b.UcretTutari,
                    calisilanGun = b.CalisilanGun,
                    toplamSaat = b.ToplamSaat,
                    hakEdis = b.HakEdis
                }).OrderByDescending(b => b.hakEdis)
            });
        }

        [HttpPost("bordro-gider-aktar")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult BordroGiderAktar([FromServices] GiderDeposu giderDeposu,DateTime baslangic, DateTime bitis, bool zorla = false)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var mevcut = giderDeposu.BordroAktarimiVarMi(baslangic, bitis);

            if (mevcut.Var && !zorla)
            {
                return Conflict(new
                {
                    mesaj = "Bu dönem için daha önce bordro aktarımı yapılmış.",
                    oncekiTarih = mevcut.Zaman.ToString("dd.MM.yyyy HH:mm"),
                    oncekiTutar = mevcut.Tutar,
                    oncekiKullanici = mevcut.Kullanici,
                    tekrarEdilebilir = true
                });
            }

            var liste = puantajDeposu.BordroHesapla(baslangic, bitis);

            decimal toplam = 0;

            foreach (var b in liste)
            {
                toplam = toplam + b.HakEdis;
            }

            if (toplam <= 0)
            {
                return BadRequest("Bu dönemde hak ediş bulunmuyor.");
            }

            var gider = new Gider
            {
                Tarih = bitis.Date,
                Kategori = GiderKategorisi.Personel,
                Tutar = Math.Round(toplam, 2),
                Aciklama = baslangic.ToString("dd.MM.yyyy") + " – " + bitis.ToString("dd.MM.yyyy") +
                           " dönemi personel hak edişi (" + liste.Count + " personel)" +
                           (zorla && mevcut.Var ? " [tekrar aktarım]" : ""),
                TekrarEden = true,
                KaydedenKullanici = AktifKullanici()
            };

            int giderId = giderDeposu.Ekle(gider);

            giderDeposu.BordroAktarimiKaydet(baslangic, bitis, giderId,
                Math.Round(toplam, 2), liste.Count, AktifKullanici());

            audit.Yaz("Ekleme", "Gider", giderId.ToString(),
                "Bordro gidere aktarıldı: " + toplam.ToString("0.00") + " ₺ · " + liste.Count + " personel" +
                (zorla && mevcut.Var ? " · TEKRAR AKTARIM" : ""));

            return Ok(new
            {
                giderId = giderId,
                tutar = Math.Round(toplam, 2),
                personelSayisi = liste.Count
            });
        }

        [HttpGet("bordro-aktarimlari")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult BordroAktarimlari([FromServices] GiderDeposu giderDeposu)
        {
            var liste = giderDeposu.BordroAktarimlari();

            return Ok(liste.Select(a => new
            {
                aktarimId = a.AktarimId,
                baslangic = a.Baslangic.ToString("yyyy-MM-dd"),
                bitis = a.Bitis.ToString("yyyy-MM-dd"),
                tutar = a.Tutar,
                personelSayisi = a.PersonelSayisi,
                aktarimZamani = a.AktarimZamani,
                kullanici = a.Kullanici
            }));
        }
    }
}