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
        private RezervasyonDeposu rezervasyonDeposu;
        private AuditServisi audit;

        public PersonelController(PersonelDeposu gelenDepo, ProgramDeposu gelenProgramDepo, RezervasyonDeposu gelenRezDepo, AuditServisi gelenAudit)
        {
            personelDeposu = gelenDepo;
            programDeposu = gelenProgramDepo;
            rezervasyonDeposu = gelenRezDepo;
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

            var aktifPersoneller = personelDeposu.TumunuGetir()
                .Where(p => p.CalismaDurumu == true)
                .OrderBy(p => p.AdSoyad)
                .ToList();

            if (aktifPersoneller.Count == 0)
            {
                return NotFound("Aktif personel bulunamadı.");
            }

            var kayitli = programDeposu.HaftayiGetir(haftaBaslangic);

            var sonuc = new List<ProgramSatiri>();

            foreach (var personel in aktifPersoneller)
            {
                var eskiKayit = kayitli.FirstOrDefault(k => k.PersonelNo == personel.PersonelNo);

                if (eskiKayit != null)
                {
                    eskiKayit.Personel = personel.AdSoyad;
                    eskiKayit.Gorev = personel.gorev.ToString();
                    sonuc.Add(eskiKayit);
                }
                else
                {
                    sonuc.Add(new ProgramSatiri
                    {
                        PersonelNo = personel.PersonelNo,
                        Personel = personel.AdSoyad,
                        Gorev = personel.gorev.ToString(),
                        Pazartesi = "Seçiniz",
                        Sali = "Seçiniz",
                        Carsamba = "Seçiniz",
                        Persembe = "Seçiniz",
                        Cuma = "Seçiniz",
                        Cumartesi = "Seçiniz",
                        Pazar = "Seçiniz"
                    });
                }
            }

            return Ok(sonuc);
        }
        [HttpGet("program-yogunluk")]
        [YetkiKontrol("Admin", "IK")]
        
        public IActionResult ProgramYogunluk(DateTime? hafta)
        {
            DateTime haftaBaslangic = hafta ?? BuHaftaninPazartesi();

            var dagilim = rezervasyonDeposu.HaftalikVardiyaDagilimi(haftaBaslangic);

            var sabahMusteri = new int[7];
            var aksamMusteri = new int[7];
            var sabahRez = new int[7];
            var aksamRez = new int[7];

            foreach (var kayit in dagilim)
            {
                if (kayit.GunSirasi < 0 || kayit.GunSirasi > 6)
                {
                    continue;
                }

                if (kayit.Vardiya == 0)
                {
                    sabahMusteri[kayit.GunSirasi] = kayit.MusteriSayisi;
                    sabahRez[kayit.GunSirasi] = kayit.RezervasyonSayisi;
                }
                else
                {
                    aksamMusteri[kayit.GunSirasi] = kayit.MusteriSayisi;
                    aksamRez[kayit.GunSirasi] = kayit.RezervasyonSayisi;
                }
            }

            return Ok(new
            {
                haftaBaslangic = haftaBaslangic.ToString("yyyy-MM-dd"),
                sabahMusteri = sabahMusteri,
                aksamMusteri = aksamMusteri,
                sabahRezervasyon = sabahRez,
                aksamRezervasyon = aksamRez
            });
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
            personel.UcretTipi = istek.UcretTipi;
            personel.UcretTutari = istek.UcretTutari;

            personelDeposu.PersonelGuncelle(personel);

            audit.Yaz("Guncelleme", "Personel", personelNo, "Personel bilgileri güncellendi.");

            return Ok(personel);
        }

        public class ProgramOlusturIstek
        {
            public DateTime BaslangicTarihi { get; set; }
        }
        [HttpGet("program-akilli")]
        [YetkiKontrol("Admin", "IK")]
        public IActionResult AkilliProgramOlustur()
        {
            var aktifPersoneller = personelDeposu.TumunuGetir().Where(p => p.CalismaDurumu == true).ToList();

            if (aktifPersoneller.Count == 0)
                return NotFound("Aktif personel bulunamadı.");


            var musteriBeklentisi = new Dictionary<string, int>
            {
                { "Pazartesi", 15 }, { "Sali", 20 },     
                { "Carsamba", 40 },  { "Persembe", 55 }, 
                { "Cuma", 100 },     { "Cumartesi", 140 }, { "Pazar", 95 } 
            };

            var program = new List<ProgramSatiri>();
            var random = new Random();
            var gunIsimleri = new[] { "Pazartesi", "Sali", "Carsamba", "Persembe", "Cuma", "Cumartesi", "Pazar" };

            
            foreach (var p in aktifPersoneller)
            {
                var satir = new ProgramSatiri
                {
                    PersonelNo = p.PersonelNo,
                    Personel = p.AdSoyad,
                    Gorev = p.gorev.ToString()
                };

                
                var izinGunleri = gunIsimleri.OrderBy(x => random.Next()).Take(2).ToList();

                foreach (var gun in gunIsimleri)
                {
                    string atanacakVardiya = "Seçiniz";

                    if (izinGunleri.Contains(gun))
                    {
                        atanacakVardiya = "İzinli";
                    }
                    else
                    {
                 
                        int musteri = musteriBeklentisi[gun];
                        string gorev = p.gorev.ToString().ToLower();

                      
                        int garsonIhtiyaci = Math.Max(2, (int)Math.Ceiling(musteri / 10.0));
                        int asciIhtiyaci = Math.Max(2, 1 + (int)Math.Ceiling(musteri / 25.0));

                      
                        bool aksamYogunlugu = musteri > 50;
                        bool aksamaAt = random.NextDouble() > (aksamYogunlugu ? 0.3 : 0.6);

                        atanacakVardiya = aksamaAt ? "16:00 - 00:00" : "08:00 - 16:00";
                    }

                    
                    typeof(ProgramSatiri).GetProperty(gun).SetValue(satir, atanacakVardiya);
                }

                program.Add(satir);
            }

            return Ok(program);
        }

    }
}