using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;
using RestoranAPI.Altyapi;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/adisyon")]
    [YetkiKontrol("Admin", "Kasiyer", "Muhasebe")]
    public class AdisyonController : ControllerBase
    {
        private AdisyonDeposu adisyonDeposu;
        private AuditServisi audit;

        public AdisyonController(AdisyonDeposu gelenDepo, AuditServisi gelenAudit)
        {
            adisyonDeposu = gelenDepo;
            audit = gelenAudit;
        }

        private string AktifKullanici()
        {
            return HttpContext.Session.GetString("KullaniciAdi");
        }

        [HttpGet("acik")]
        public IActionResult AcikAdisyonlar()
        {
            return Ok(adisyonDeposu.AcikAdisyonlar());
        }

        [HttpGet]
        public IActionResult Adisyonlar(DateTime? baslangic, DateTime? bitis, AdisyonDurumu? durum, int sayfa = 1, int sayfaBoyutu = 50)
        {
            if (sayfa < 1)
            {
                sayfa = 1;
            }

            if (sayfaBoyutu < 1 || sayfaBoyutu > 200)
            {
                sayfaBoyutu = 50;
            }

            var sonuc = adisyonDeposu.SayfaliGetir(baslangic, bitis, durum, sayfa, sayfaBoyutu);

            return Ok(new
            {
                kayitlar = sonuc.Kayitlar,
                toplamAdet = sonuc.ToplamAdet,
                sayfa = sayfa,
                sayfaBoyutu = sayfaBoyutu,
                toplamSayfa = (int)Math.Ceiling(sonuc.ToplamAdet / (double)sayfaBoyutu)
            });
        }

        [HttpGet("{adisyonNo}")]
        public IActionResult Detay(string adisyonNo)
        {
            var adisyon = adisyonDeposu.NumaraylaBul(adisyonNo);

            if (adisyon == null)
            {
                return NotFound("Adisyon bulunamadı.");
            }
            var kalemler = adisyonDeposu.KalemleriGetir(adisyonNo, true);
            var odemeler = adisyonDeposu.OdemeleriGetir(adisyonNo);
            var masaBilgi = adisyonDeposu.AdisyonMasalari(adisyonNo);

            adisyon.BagliMasalar = masaBilgi.Masalar;
            adisyon.ToplamKapasite = masaBilgi.ToplamKapasite;

            return Ok(new
            {
                adisyon = adisyon,
                kalemler = kalemler,
                odemeler = odemeler
            });
        }

        [HttpGet("masa/{masaNo}")]
        public IActionResult MasadakiAdisyon(string masaNo)
        {
            var adisyon = adisyonDeposu.MasadakiAcikAdisyon(masaNo);

            if (adisyon == null)
            {
                return NotFound("Bu masada açık adisyon bulunmuyor.");
            }



            var kalemler = adisyonDeposu.KalemleriGetir(adisyon.AdisyonNo, false);
            var masaBilgi = adisyonDeposu.AdisyonMasalari(adisyon.AdisyonNo);

            adisyon.BagliMasalar = masaBilgi.Masalar;
            adisyon.ToplamKapasite = masaBilgi.ToplamKapasite;

            return Ok(new
            {
                adisyon = adisyon,
                kalemler = kalemler
            });
        }

        [HttpPost]
        public IActionResult AdisyonAc(AdisyonAcIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.MasaNo))
            {
                return BadRequest("Masa numarası boş olamaz.");
            }

            if (istek.KisiSayisi < 1)
            {
                return BadRequest("Kişi sayısı en az 1 olmalıdır.");
            }

            try
            {
                string adisyonNo = adisyonDeposu.AdisyonAc(
                    istek.MasaNo, istek.RezNo, istek.KisiSayisi, istek.Aciklama, AktifKullanici());

                audit.Yaz("Ekleme", "Adisyon", adisyonNo,
                    istek.MasaNo + " masasına " + istek.KisiSayisi + " kişilik adisyon açıldı." +
                    (string.IsNullOrWhiteSpace(istek.RezNo) ? "" : " Rezervasyon: " + istek.RezNo));

                return Ok(adisyonDeposu.NumaraylaBul(adisyonNo));
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }
        [HttpPost("{adisyonNo}/masa-ekle")]
        public IActionResult MasaEkle(string adisyonNo, MasaEkleIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.MasaNo))
            {
                return BadRequest("Masa numarası boş olamaz.");
            }

            try
            {
                adisyonDeposu.AdisyonaMasaEkle(adisyonNo, istek.MasaNo, AktifKullanici());

                var bilgi = adisyonDeposu.AdisyonMasalari(adisyonNo);

                audit.Yaz("Guncelleme", "Adisyon", adisyonNo,
                    istek.MasaNo + " masası birleştirildi. Masalar: " + string.Join(", ", bilgi.Masalar) +
                    " · Toplam kapasite: " + bilgi.ToplamKapasite);

                return Ok(new
                {
                    masalar = bilgi.Masalar,
                    toplamKapasite = bilgi.ToplamKapasite
                });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpDelete("{adisyonNo}/masa/{masaNo}")]
        public IActionResult MasaCikar(string adisyonNo, string masaNo)
        {
            try
            {
                adisyonDeposu.AdisyondanMasaCikar(adisyonNo, masaNo);

                var bilgi = adisyonDeposu.AdisyonMasalari(adisyonNo);

                audit.Yaz("Guncelleme", "Adisyon", adisyonNo,
                    masaNo + " masası ayrıldı. Kalan masalar: " + string.Join(", ", bilgi.Masalar));

                return Ok(new
                {
                    masalar = bilgi.Masalar,
                    toplamKapasite = bilgi.ToplamKapasite
                });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }
        [HttpPut("{adisyonNo}/kisi-sayisi")]
        public IActionResult KisiSayisiGuncelle(string adisyonNo, KisiSayisiIstek istek)
        {
            if (istek.KisiSayisi < 1)
            {
                return BadRequest("Kişi sayısı en az 1 olmalıdır.");
            }

            try
            {
                int kapasite = adisyonDeposu.KisiSayisiGuncelle(adisyonNo, istek.KisiSayisi);

                audit.Yaz("Guncelleme", "Adisyon", adisyonNo,
                    "Kişi sayısı " + istek.KisiSayisi + " olarak güncellendi. Kapasite: " + kapasite);

                return Ok(new
                {
                    kisiSayisi = istek.KisiSayisi,
                    toplamKapasite = kapasite
                });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }
        [HttpPost("{adisyonNo}/kalem")]
        public IActionResult KalemEkle(string adisyonNo, KalemEkleIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.MenuKodu))
            {
                return BadRequest("Menü kodu boş olamaz.");
            }

            if (istek.Adet < 1)
            {
                return BadRequest("Adet en az 1 olmalıdır.");
            }

            try
            {
                var sonuc = adisyonDeposu.KalemEkle(
                    adisyonNo, istek.MenuKodu, istek.Adet, istek.Aciklama, AktifKullanici());

                audit.Yaz("Ekleme", "AdisyonKalem", adisyonNo,
                    istek.MenuKodu + " x" + istek.Adet + " eklendi. Yeni toplam: " + sonuc.ToplamTutar.ToString("0.00") + " ₺");

                return Ok(new
                {
                    kalemId = sonuc.KalemId,
                    toplamTutar = sonuc.ToplamTutar
                });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpDelete("kalem/{kalemId}")]
        public IActionResult KalemIptal(int kalemId)
        {
            try
            {
                decimal yeniToplam = adisyonDeposu.KalemIptal(kalemId, AktifKullanici());

                audit.Yaz("Iptal", "AdisyonKalem", kalemId.ToString(),
                    "Sipariş kalemi iptal edildi. Yeni toplam: " + yeniToplam.ToString("0.00") + " ₺");

                return Ok(new { toplamTutar = yeniToplam });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpPost("{adisyonNo}/odeme")]
        public IActionResult OdemeAl(string adisyonNo, OdemeIstek istek)
        {
            if (istek.Tutar <= 0)
            {
                return BadRequest("Ödeme tutarı 0'dan büyük olmalıdır.");
            }

            try
            {
                var sonuc = adisyonDeposu.OdemeAl(adisyonNo, istek.Tutar, istek.OdemeTipi, AktifKullanici());

                audit.Yaz("Odeme", "Adisyon", adisyonNo,
                    istek.Tutar.ToString("0.00") + " ₺ " + istek.OdemeTipi +
                    " ödeme alındı. Kalan: " + sonuc.Kalan.ToString("0.00") + " ₺");

                return Ok(new
                {
                    odenenToplam = sonuc.OdenenToplam,
                    kalanTutar = sonuc.Kalan,
                    tamamlandiMi = sonuc.TamamlandiMi
                });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpPost("{adisyonNo}/kapat")]
        public IActionResult AdisyonKapat(string adisyonNo)
        {
            try
            {
                adisyonDeposu.AdisyonKapat(adisyonNo, AktifKullanici());

                var adisyon = adisyonDeposu.NumaraylaBul(adisyonNo);

                audit.Yaz("Kapatma", "Adisyon", adisyonNo,
                    adisyon.MasaNo + " masası kapatıldı. Tutar: " + adisyon.ToplamTutar.ToString("0.00") +
                    " ₺ · Süre: " + adisyon.GecenDakika + " dk");

                return Ok(adisyon);
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpGet("gun-sonu")]
        [YetkiKontrol("Admin", "Muhasebe", "Kasiyer")]
        public IActionResult GunSonu(DateTime tarih)
        {
            if (tarih == default || tarih.Year < 2000)
            {
                return BadRequest("Geçerli bir tarih seçmelisiniz.");
            }

            var ozet = adisyonDeposu.GunSonuOzeti(tarih);

            return Ok(new
            {
                tarih = tarih.ToString("yyyy-MM-dd"),
                toplamCiro = ozet.ToplamCiro,
                adisyonSayisi = ozet.AdisyonSayisi,
                ortalamaFis = ozet.OrtalamaFis,
                toplamMusteri = ozet.ToplamMusteri,
                kisiBasiOrtalama = ozet.ToplamMusteri > 0
                    ? Math.Round(ozet.ToplamCiro / ozet.ToplamMusteri, 2)
                    : 0,
                odemeDagilimi = ozet.OdemeDagilimi.Select(d => new
                {
                    tip = d.Tip,
                    tutar = d.Tutar,
                    adet = d.Adet
                })
            });
        }

        [HttpGet("cok-satanlar")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult CokSatanlar(DateTime baslangic, DateTime bitis, int adet = 10)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            if (adet < 1 || adet > 50)
            {
                adet = 10;
            }

            var liste = adisyonDeposu.CokSatanlar(baslangic, bitis, adet);

            return Ok(liste.Select(s => new
            {
                menuKodu = s.MenuKodu,
                urunAdi = s.UrunAdi,
                toplamAdet = s.ToplamAdet,
                toplamTutar = s.ToplamTutar
            }));
        }
    }
}