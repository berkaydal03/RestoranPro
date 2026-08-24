using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Altyapi;
using RestoranAPI.Depolar;
using RestoranAPI.Models;
using RestoranAPI.Servisler;
using System;
using System.Linq;

namespace RestoranAPI.Controllers
{

    [ApiController]
    [Route("api/rezervasyonlar")]
    [YetkiKontrol("Admin", "Kasiyer", "Muhasebe")]
    public class RezervasyonController : ControllerBase
    {
        private AuditServisi audit;
        private RezervasyonDeposu rezervasyonDeposu;
        private RezervasyonServisi rezServisi;

        public RezervasyonController(RezervasyonDeposu gelenDepo, RezervasyonServisi gelenServis, AuditServisi gelenAudit)
        {
            rezervasyonDeposu = gelenDepo;
            rezServisi = gelenServis;
            audit = gelenAudit;
        }

   
        
        [HttpGet]
        [YetkiKontrol("Admin", "Kasiyer", "Muhasebe")]
        public IActionResult TumRezervasyonlar(DateTime? baslangic, DateTime? bitis, Durum? durum, int sayfa = 1, int sayfaBoyutu = 50)
        {
            if (sayfa < 1)
            {
                sayfa = 1;
            }

            if (sayfaBoyutu < 1 || sayfaBoyutu > 200)
            {
                sayfaBoyutu = 50;
            }

            var sonuc = rezervasyonDeposu.SayfaliGetir(baslangic, bitis, durum, sayfa, sayfaBoyutu);

            return Ok(new
            {
                kayitlar = sonuc.Kayitlar,
                toplamAdet = sonuc.ToplamAdet,
                sayfa = sayfa,
                sayfaBoyutu = sayfaBoyutu,
                toplamSayfa = (int)Math.Ceiling(sonuc.ToplamAdet / (double)sayfaBoyutu)
            });
        }

        [HttpGet("{rezNo}")]
        public IActionResult RezervasyonDetay(string rezNo)
        {
            Rezervasyon rez = rezervasyonDeposu.NumaraylaBul(rezNo);

            if (rez == null)
            {
                return NotFound("Bu numarada bir rezervasyon bulunamadı.");
            }

            return Ok(rez);
        }

        [HttpPost]
        public IActionResult RezervasyonOlustur(RezervasyonIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.AdSoyad))
            {
                return BadRequest("Ad soyad boş olamaz.");
            }

            if (string.IsNullOrWhiteSpace(istek.TelNo))
            {
                return BadRequest("Telefon numarası boş olamaz.");
            }

            if (!istek.TelNo.All(char.IsDigit))
            {
                return BadRequest("Telefon numarası sadece rakamlardan oluşmalıdır.");
            }

            if (istek.KisiSayisi <= 0)
            {
                return BadRequest("Kişi sayısı 0'dan büyük olmalıdır.");
            }

            if (istek.RezZaman < DateTime.Now)
            {
                return BadRequest("Geçmiş bir tarihe rezervasyon oluşturulamaz.");
            }

            try
            {
                Rezervasyon yeniRez = rezServisi.RezervasyonOlustur(
    istek.AdSoyad, istek.TelNo, istek.KisiSayisi, istek.RezZaman,
    istek.OzelNot, istek.SecilenMasaNo, istek.Kaynak);

                if (yeniRez == null)
                {
                    return Conflict("Bu saat için uygun masa bulunmamaktadır.");
                }

                audit.Yaz("Ekleme", "Rezervasyon", yeniRez.RezNo,
     yeniRez.AdSoyad + " adına " + yeniRez.KisiSayisi + " kişilik, " +
     yeniRez.RezZaman.ToString("dd.MM.yyyy HH:mm") + " saatinde, masa: " + yeniRez.AtananMasaNo +
     " · Kaynak: " + yeniRez.Kaynak);

                return Ok(yeniRez);
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpPut("{rezNo}/zaman")]
        public IActionResult ZamanGuncelle(string rezNo, ZamanGuncelleIstek istek)
        {
            Rezervasyon rez = rezervasyonDeposu.NumaraylaBul(rezNo);

            if (rez == null)
            {
                return NotFound("Bu numarada bir rezervasyon bulunamadı.");
            }

            if (rez.RezDurum == Durum.IptalEdildi || rez.RezDurum == Durum.Tamamlandi)
            {
                return BadRequest("Tamamlanmış veya iptal edilmiş rezervasyonlar güncellenemez.");
            }

            if (istek.YeniZaman < DateTime.Now)
            {
                return BadRequest("Geçmiş bir tarihe güncelleme yapılamaz.");
            }

            DateTime eskiZaman = rez.RezZaman;

            try
            {
                if (!rezServisi.ZamanGuncelle(rez, istek.YeniZaman))
                {
                    return Conflict("Bu saat için uygun masa bulunmamaktadır.");
                }
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }

            audit.Yaz("Guncelleme", "Rezervasyon", rezNo,
                "Zaman: " + eskiZaman.ToString("dd.MM.yyyy HH:mm") + " → " + rez.RezZaman.ToString("dd.MM.yyyy HH:mm") +
                ", Masa: " + rez.AtananMasaNo);

            return Ok(rez);
        }

        [HttpPut("{rezNo}/kisi-sayisi")]
        public IActionResult KisiSayisiGuncelle(string rezNo, KisiSayisiGuncelleIstek istek)
        {
            Rezervasyon rez = rezervasyonDeposu.NumaraylaBul(rezNo);

            if (rez == null)
            {
                return NotFound("Bu numarada bir rezervasyon bulunamadı.");
            }

            if (rez.RezDurum == Durum.IptalEdildi || rez.RezDurum == Durum.Tamamlandi)
            {
                return BadRequest("Tamamlanmış veya iptal edilmiş rezervasyonlar güncellenemez.");
            }

            if (istek.YeniKisiSayisi <= 0)
            {
                return BadRequest("Kişi sayısı 0'dan büyük olmalıdır.");
            }

            int eskiSayi = rez.KisiSayisi;

            try
            {
                if (!rezServisi.KisiSayisiGuncelle(rez, istek.YeniKisiSayisi))
                {
                    return Conflict("Bu kişi sayısı için uygun masa bulunmamaktadır.");
                }
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }

            audit.Yaz("Guncelleme", "Rezervasyon", rezNo,
                "Kişi sayısı: " + eskiSayi + " → " + rez.KisiSayisi + ", Masa: " + rez.AtananMasaNo);

            return Ok(rez);
        }

        [HttpPut("{rezNo}/durum")]
        public IActionResult DurumGuncelle(string rezNo, DurumGuncelleIstek istek)
        {
            Rezervasyon rez = rezervasyonDeposu.NumaraylaBul(rezNo);

            if (rez == null) return NotFound("Bu numarada bir rezervasyon bulunamadı.");

            if (!Enum.IsDefined(typeof(Durum), istek.YeniDurum))
            {
                return BadRequest("Geçersiz rezervasyon durumu.");
            }

            if (rez.RezDurum == Durum.IptalEdildi || rez.RezDurum == Durum.Tamamlandi)
            {
                return BadRequest("Tamamlanmış veya iptal edilmiş rezervasyonların durumu değiştirilemez.");
            }

            // İptal, masayı da serbest bırakması gerektiği için ayrı uçtan yapılır.
            if (istek.YeniDurum == Durum.IptalEdildi)
            {
                return BadRequest("İptal için rezervasyon iptal ucunu kullanın.");
            }

            var eskiDurum = rez.RezDurum;
            rez.RezDurum = istek.YeniDurum;
            rezervasyonDeposu.RezervasyonGuncelle(rez);
            audit.Yaz("Guncelleme", "Rezervasyon", rezNo,
    "Durum: " + eskiDurum + " → " + rez.RezDurum);
            return Ok(rez);
        }

        [HttpDelete("{rezNo}")]
        public IActionResult RezervasyonIptal(string rezNo)
        {
            Rezervasyon rez = rezervasyonDeposu.NumaraylaBul(rezNo);

            if (rez == null) return NotFound("Bu numarada bir rezervasyon bulunamadı.");

            if (rez.RezDurum == Durum.IptalEdildi)
            {
                return BadRequest("Bu rezervasyon zaten iptal edilmiş.");
            }

         
            if (rez.RezDurum == Durum.Onaylandi || rez.RezDurum == Durum.MusteriGeldi || rez.RezDurum == Durum.Tamamlandi)
            {
                return BadRequest("Onaylanmış veya işlemi başlamış rezervasyonlar iptal edilemez.");
            }
            string eskiMasa = rez.AtananMasaNo;
            rez.RezDurum = Durum.IptalEdildi;
            rez.AtananMasaNo = null;
            rezervasyonDeposu.RezervasyonGuncelle(rez);
            audit.Yaz("Iptal", "Rezervasyon", rezNo,
    "Rezervasyon iptal edildi. Serbest kalan masa: " + eskiMasa);
            return Ok("Rezervasyon iptal edilmiştir.");
        }
    }
}