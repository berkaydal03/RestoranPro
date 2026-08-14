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
    [Route("api/personeller")]
    [YetkiKontrol("Admin", "Muhasebe", "IK")]
    public class PersonelController : ControllerBase
    {
        private PersonelDeposu personelDeposu;
        private ProgramDeposu programDeposu;
        private AuditServisi audit;

        public PersonelController(PersonelDeposu gelenDepo, ProgramDeposu gelenProgramDepo, AuditServisi gelenAudit)
        {
            personelDeposu = gelenDepo;
            programDeposu = gelenProgramDepo;
            audit = gelenAudit;
        }

        [HttpGet]
        public IActionResult TumPersoneller()
        {
            return Ok(personelDeposu.TumunuGetir());
        }
        [HttpGet("program")]
        [YetkiKontrol("Admin", "IK")]
        public IActionResult ProgramiGetir(DateTime? hafta)
        {
            DateTime haftaBaslangic = hafta ?? BuHaftaninPazartesi();

            var kayitli = programDeposu.HaftayiGetir(haftaBaslangic);

            if (kayitli.Count > 0)
            {
                return Ok(kayitli);
            }

            var aktifPersoneller = personelDeposu.TumunuGetir()
                .Where(p => p.CalismaDurumu == true)
                .ToList();

            if (aktifPersoneller.Count == 0)
            {
                return NotFound("Aktif personel bulunamadı.");
            }

            var taslak = aktifPersoneller.Select(p => new ProgramSatiri
            {
                PersonelNo = p.PersonelNo,
                Personel = p.AdSoyad,
                Pazartesi = "Seçiniz",
                Sali = "Seçiniz",
                Carsamba = "Seçiniz",
                Persembe = "Seçiniz",
                Cuma = "Seçiniz",
                Cumartesi = "Seçiniz",
                Pazar = "Seçiniz"
            }).ToList();

            return Ok(taslak);
        }

        private DateTime BuHaftaninPazartesi()
        {
            DateTime bugun = DateTime.Now.Date;
            int fark = (int)bugun.DayOfWeek - (int)DayOfWeek.Monday;
            if (fark < 0)
            {
                fark = fark + 7;
            }
            return bugun.AddDays(-fark);
        }

        [HttpPost("program-kaydet")]
        [YetkiKontrol("Admin", "IK")]
        public IActionResult ProgramKaydet([FromBody] ProgramKaydetIstek istek)
        {
            if (istek.Satirlar == null || istek.Satirlar.Count == 0)
            {
                return BadRequest("Kaydedilecek program satırı bulunamadı.");
            }

            DateTime hafta = istek.HaftaBaslangic == default ? BuHaftaninPazartesi() : istek.HaftaBaslangic.Date;

            if (hafta < BuHaftaninPazartesi())
            {
                return BadRequest("Geçmiş haftaların programı düzenlenemez.");
            }

            programDeposu.HaftayiKaydet(hafta, istek.Satirlar);

            programDeposu.HaftayiKaydet(hafta, istek.Satirlar);

            audit.Yaz("Guncelleme", "HaftalikProgram", hafta.ToString("dd.MM.yyyy"),
                istek.Satirlar.Count + " personel için haftalık program kaydedildi.");

            return Ok("Program başarıyla kaydedildi.");
        }


        [HttpPost]
        public IActionResult PersonelEkle(Eleman yeniPersonel)
        {
            if (personelDeposu.PersonelVarMi(yeniPersonel.PersonelNo))
            {
                return BadRequest("Bu personel numarası zaten mevcut.");
            }

            personelDeposu.Ekle(yeniPersonel);

            audit.Yaz("Ekleme", "Personel", yeniPersonel.PersonelNo, yeniPersonel.AdSoyad + " sisteme eklendi.");

            return Ok(yeniPersonel);
        }

        [HttpPut("{personelNo}")]
        public IActionResult PersonelGuncelle(string personelNo, PersonelGuncelleIstek istek)
        {
            Eleman personel = personelDeposu.NumaraylaBul(personelNo);

            if (personel == null)
            {
                return NotFound("Bu numarada bir personel bulunamadı.");
            }

            personel.AdSoyad = istek.AdSoyad;
            personel.gorev = istek.Gorev;
            personel.CalismaDurumu = istek.CalismaDurumu;
            personelDeposu.PersonelGuncelle(personel);

            audit.Yaz("Guncelleme", "Personel", personelNo, "Personel bilgileri güncellendi.");

            return Ok(personel);
        }

        public class ProgramOlusturIstek
        {
            public DateTime BaslangicTarihi { get; set; }
        }
      
    }
}