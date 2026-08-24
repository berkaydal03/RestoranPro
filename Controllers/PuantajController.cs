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
        /// <summary>
        /// Dönem bordrosunu iki ayrı grup halinde döner: günlük ücretliler ve
        /// aylık ücretliler. Gruplar ayrı hesaplanıp ayrı aktarıldığı için
        /// tek bir birleşik toplam üzerinden işlem yapılmaz.
        /// </summary>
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

            var gunluk = BordroGrubu(baslangic, bitis, UcretTipi.Gunluk);
            var aylik = BordroGrubu(baslangic, bitis, UcretTipi.Aylik);

            return Ok(new
            {
                baslangic = baslangic.ToString("yyyy-MM-dd"),
                bitis = bitis.ToString("yyyy-MM-dd"),
                gunluk = gunluk,
                aylik = aylik,
                genelToplam = Math.Round(gunluk.ToplamHakEdis + aylik.ToplamHakEdis, 2)
            });
        }

        /// <summary>
        /// Bordro yanıtındaki bir ücret tipi grubu. Demet (ValueTuple) yerine
        /// sınıf kullanılır: System.Text.Json demet alan adlarını serileştirmez,
        /// yanıt boş nesne olarak giderdi.
        /// </summary>
        public class BordroGrubuSonucu
        {
            public int PersonelSayisi { get; set; }
            public decimal ToplamHakEdis { get; set; }
            public List<BordroSatiri> Satirlar { get; set; } = new List<BordroSatiri>();
        }

        public class BordroSatiri
        {
            public string PersonelNo { get; set; }
            public string AdSoyad { get; set; }
            public string Gorev { get; set; }
            public string UcretTipi { get; set; }
            public decimal UcretTutari { get; set; }
            public decimal GunlukKarsilik { get; set; }
            public int CalisilanGun { get; set; }
            public decimal ToplamSaat { get; set; }
            public decimal HakEdis { get; set; }
        }

        /// <summary>
        /// Aralık, başladığı ayın ilk gününden aynı ayın son gününe kadar
        /// tam bir ayı kapsıyor mu?
        /// </summary>
        private bool TamAyAraligiMi(DateTime baslangic, DateTime bitis)
        {
            if (baslangic.Year != bitis.Year || baslangic.Month != bitis.Month)
            {
                return false;
            }

            if (baslangic.Day != 1)
            {
                return false;
            }

            return bitis.Day == DateTime.DaysInMonth(bitis.Year, bitis.Month);
        }

        private BordroGrubuSonucu BordroGrubu(DateTime baslangic, DateTime bitis, UcretTipi ucretTipi)
        {
            var liste = puantajDeposu.BordroHesapla(baslangic, bitis, ucretTipi);

            decimal toplam = 0;

            foreach (var b in liste)
            {
                toplam = toplam + b.HakEdis;
            }

            return new BordroGrubuSonucu
            {
                PersonelSayisi = liste.Count,
                ToplamHakEdis = Math.Round(toplam, 2),
                Satirlar = liste.Select(b => new BordroSatiri
                {
                    PersonelNo = b.PersonelNo,
                    AdSoyad = b.AdSoyad,
                    Gorev = b.Gorev,
                    UcretTipi = b.UcretTipi,
                    UcretTutari = b.UcretTutari,
                    GunlukKarsilik = b.GunlukKarsilik,
                    CalisilanGun = b.CalisilanGun,
                    ToplamSaat = b.ToplamSaat,
                    HakEdis = b.HakEdis
                }).OrderByDescending(b => b.HakEdis).ToList()
            };
        }

        /// <summary>
        /// Bir ücret tipinin dönem hak edişini Personel kategorisinde gider
        /// olarak kaydeder. Günlük ve aylık bordro ayrı gider kayıtları
        /// oluşturur; mükerrer aktarım kontrolü de ücret tipi bazındadır.
        /// </summary>
        [HttpPost("bordro-gider-aktar")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult BordroGiderAktar([FromServices] GiderDeposu giderDeposu, DateTime baslangic, DateTime bitis, UcretTipi ucretTipi, bool zorla = false, bool donemZorla = false)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            if (!Enum.IsDefined(typeof(UcretTipi), ucretTipi))
            {
                return BadRequest("Ücret tipi Gunluk veya Aylik olmalıdır.");
            }

            string tipAdi = ucretTipi == UcretTipi.Aylik ? "Aylık" : "Günlük";

            // Aylık hak ediş dönem başına tam maaş olduğu için kısmî bir aralık
            // seçilirse tutar yanıltıcı olur. Mükerrer aktarımda olduğu gibi
            // uyarılır, kullanıcı onaylarsa zorla geçilebilir.
            if (ucretTipi == UcretTipi.Aylik && !TamAyAraligiMi(baslangic, bitis) && !donemZorla)
            {
                return Conflict(new
                {
                    mesaj = "Seçili dönem ayın tamamını kapsamıyor. Aylık bordro tam ay aralığıyla aktarılmalıdır.",
                    ucretTipi = tipAdi,
                    baslangic = baslangic.ToString("dd.MM.yyyy"),
                    bitis = bitis.ToString("dd.MM.yyyy"),
                    onerilenBaslangic = new DateTime(bitis.Year, bitis.Month, 1).ToString("yyyy-MM-dd"),
                    onerilenBitis = new DateTime(bitis.Year, bitis.Month,
                        DateTime.DaysInMonth(bitis.Year, bitis.Month)).ToString("yyyy-MM-dd"),
                    eksikDonem = true,
                    tekrarEdilebilir = true
                });
            }

            var mevcut = giderDeposu.BordroAktarimiVarMi(baslangic, bitis, ucretTipi);

            if (mevcut.Var && !zorla)
            {
                return Conflict(new
                {
                    mesaj = "Bu dönem için daha önce " + tipAdi.ToLower() + " bordro aktarımı yapılmış.",
                    ucretTipi = tipAdi,
                    oncekiTarih = mevcut.Zaman.ToString("dd.MM.yyyy HH:mm"),
                    oncekiTutar = mevcut.Tutar,
                    oncekiKullanici = mevcut.Kullanici,
                    tekrarEdilebilir = true
                });
            }

            var liste = puantajDeposu.BordroHesapla(baslangic, bitis, ucretTipi);

            decimal toplam = 0;

            foreach (var b in liste)
            {
                toplam = toplam + b.HakEdis;
            }

            if (toplam <= 0)
            {
                return BadRequest("Bu dönemde " + tipAdi.ToLower() + " ücretli personel için hak ediş bulunmuyor.");
            }

            var gider = new Gider
            {
                Tarih = bitis.Date,
                Kategori = GiderKategorisi.Personel,
                Tutar = Math.Round(toplam, 2),
                Aciklama = baslangic.ToString("dd.MM.yyyy") + " – " + bitis.ToString("dd.MM.yyyy") +
                           " dönemi " + tipAdi.ToLower() + " ücretli personel hak edişi (" + liste.Count + " personel)" +
                           (zorla && mevcut.Var ? " [tekrar aktarım]" : ""),
                TekrarEden = true,
                KaydedenKullanici = AktifKullanici()
            };

            int giderId = giderDeposu.Ekle(gider);

            giderDeposu.BordroAktarimiKaydet(baslangic, bitis, ucretTipi, giderId,
                Math.Round(toplam, 2), liste.Count, AktifKullanici());

            audit.Yaz("Ekleme", "Gider", giderId.ToString(),
                tipAdi + " bordro gidere aktarıldı: " + toplam.ToString("0.00") + " ₺ · " + liste.Count + " personel" +
                (zorla && mevcut.Var ? " · TEKRAR AKTARIM" : ""));

            return Ok(new
            {
                giderId = giderId,
                ucretTipi = tipAdi,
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
                ucretTipi = a.UcretTipi == UcretTipi.Aylik ? "Aylık" : "Günlük",
                tutar = a.Tutar,
                personelSayisi = a.PersonelSayisi,
                aktarimZamani = a.AktarimZamani,
                kullanici = a.Kullanici
            }));
        }
    }
}