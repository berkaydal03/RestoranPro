using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;
using System.Linq;
using System;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/rezervasyonlar")]
    public class RezervasyonController : ControllerBase
    {
        private RezervasyonDeposu rezervasyonDeposu;
        private RezervasyonServisi rezServisi;

        public RezervasyonController(RezervasyonDeposu gelenDepo, RezervasyonServisi gelenServis)
        {
            rezervasyonDeposu = gelenDepo;
            rezServisi = gelenServis;
        }

   
        [HttpGet("uygun-masalar")]
        public IActionResult UygunMasalar(int kisiSayisi, DateTime tarih)
        {
            if (kisiSayisi <= 0 || kisiSayisi > 4)
            {
                return BadRequest("Kişi sayısı maksimum 4 kişi olarak belirtilebilir.");
            }

            var masalar = rezServisi.UygunMasalariGetir(kisiSayisi, tarih);
            return Ok(masalar);
        }

        [HttpGet]
        public IActionResult TumRezervasyonlar(DateTime? baslangic, DateTime? bitis, Durum? durum)
        {
       
            var liste = rezervasyonDeposu.TumunuGetir().AsEnumerable();

            if (baslangic.HasValue)
            {
                liste = liste.Where(r => r.RezZaman.Date >= baslangic.Value.Date);
            }

            if (bitis.HasValue)
            {
                liste = liste.Where(r => r.RezZaman.Date <= bitis.Value.Date);
            }

            if (durum.HasValue)
            {
                liste = liste.Where(r => r.RezDurum == durum.Value);
            }

            return Ok(liste.OrderBy(r => r.RezZaman).ToList());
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
       
            if (istek.KisiSayisi <= 0 || istek.KisiSayisi > 4)
            {
                return BadRequest("Kişi sayısı maksimum 4 kişi olarak belirtilebilir.");
            }

          
            if (!istek.TelNo.All(char.IsDigit))
            {
                return BadRequest("Telefon numarası sadece rakamlardan oluşmalıdır.");
            }

            if (istek.RezZaman < DateTime.Now)
            {
                return BadRequest("Geçmiş bir tarihe rezervasyon oluşturulamaz.");
            }

     
            Rezervasyon yeniRez = rezServisi.RezervasyonOlustur(istek.AdSoyad, istek.TelNo, istek.KisiSayisi, istek.RezZaman, istek.OzelNot, istek.SecilenMasaNo);

            if (yeniRez == null)
            {
                return Conflict("Kayıt oluşturulamadı.");
            }

            return Ok(yeniRez);
        }

        [HttpPut("{rezNo}/zaman")]
        public IActionResult ZamanGuncelle(string rezNo, ZamanGuncelleIstek istek)
        {
            Rezervasyon rez = rezervasyonDeposu.NumaraylaBul(rezNo);

            if (rez == null) return NotFound("Bu numarada bir rezervasyon bulunamadı.");

          
            if (rez.RezZaman < DateTime.Now)
            {
                return BadRequest("Geçmiş tarihteki rezervasyonlar güncellenemez, sadece görüntülenebilir.");
            }

            if (rez.RezDurum == Durum.IptalEdildi || rez.RezDurum == Durum.Tamamlandi)
            {
                return BadRequest("Tamamlanmış veya iptal edilmiş rezervasyonlar güncellenemez.");
            }

            if (istek.YeniZaman < DateTime.Now)
            {
                return BadRequest("Geçmiş bir tarihe güncelleme yapılamaz.");
            }

            if (!rezServisi.ZamanGuncelle(rez, istek.YeniZaman))
            {
                return Conflict("Bu saat için uygun masa bulunmamaktadır.");
            }

            return Ok(rez);
        }

        [HttpPut("{rezNo}/kisi-sayisi")]
        public IActionResult KisiSayisiGuncelle(string rezNo, KisiSayisiGuncelleIstek istek)
        {
            Rezervasyon rez = rezervasyonDeposu.NumaraylaBul(rezNo);

            if (rez == null) return NotFound("Bu numarada bir rezervasyon bulunamadı.");

            
            if (rez.RezZaman < DateTime.Now)
            {
                return BadRequest("Geçmiş tarihteki rezervasyonlar güncellenemez, sadece görüntülenebilir.");
            }

            if (rez.RezDurum == Durum.IptalEdildi || rez.RezDurum == Durum.Tamamlandi)
            {
                return BadRequest("Tamamlanmış veya iptal edilmiş rezervasyonlar güncellenemez.");
            }

   
            if (istek.YeniKisiSayisi <= 0 || istek.YeniKisiSayisi > 4)
            {
                return BadRequest("Kişi sayısı maksimum 4 kişi olarak belirtilebilir.");
            }

            if (!rezServisi.KisiSayisiGuncelle(rez, istek.YeniKisiSayisi))
            {
                return Conflict("Bu kişi sayısı için uygun masa bulunmamaktadır.");
            }

            return Ok(rez);
        }

        [HttpPut("{rezNo}/durum")]
        public IActionResult DurumGuncelle(string rezNo, DurumGuncelleIstek istek)
        {
            Rezervasyon rez = rezervasyonDeposu.NumaraylaBul(rezNo);

            if (rez == null) return NotFound("Bu numarada bir rezervasyon bulunamadı.");

            rez.RezDurum = istek.YeniDurum;
            rezervasyonDeposu.RezervasyonGuncelle(rez);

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

            rez.RezDurum = Durum.IptalEdildi;
            rez.AtananMasaNo = null;
            rezervasyonDeposu.RezervasyonGuncelle(rez);

            return Ok("Rezervasyon iptal edilmiştir.");
        }
    }
}