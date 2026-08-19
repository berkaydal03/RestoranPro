using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Altyapi;
using RestoranAPI.Depolar;
using RestoranAPI.Models;
using RestoranAPI.Servisler;
using System.Linq;
namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/raporlar")]
    [YetkiKontrol("Admin", "Muhasebe")]
    public class RaporController : ControllerBase
    {
        private RezervasyonDeposu rezervasyonDeposu;
        private PersonelHesaplamaBotu personelHesapla;
        private MasaDeposu masaDeposu;
        private AuditServisi audit;

        public RaporController(RezervasyonDeposu gelenDepo, PersonelHesaplamaBotu gelenHesapla, MasaDeposu gelenMasaDepo, AuditServisi gelenAudit)
        {
            rezervasyonDeposu = gelenDepo;
            personelHesapla = gelenHesapla;
            masaDeposu = gelenMasaDepo;
            audit = gelenAudit;
        }

        [HttpGet("personel-ihtiyaci")]
        public IActionResult PersonelIhtiyaci(DateTime baslangic, DateTime bitis)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var ozet = rezervasyonDeposu.AralikDetayGetir(baslangic, bitis);

            int garson = personelHesapla.GarsonSayisiHesapla(ozet.ToplamMusteri);
            int komi = personelHesapla.KomiSayisiHesapla(garson);

            return Ok(new
            {
                ToplamRezervasyon = ozet.ToplamRez,
                ToplamMusteri = ozet.ToplamMusteri,
                GerekliGarson = garson,
                GerekliKomi = komi,
                GerekliKarsilama = personelHesapla.MinimumKarsilamaPersoneli,
                GerekliKasa = personelHesapla.MinimumKasaPersoneli
            });
        }

        [HttpGet("gunluk-ozet")]
        
        public IActionResult GunlukOzet(DateTime baslangic, DateTime bitis)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var ozet = rezervasyonDeposu.AralikDetayGetir(baslangic, bitis);
            var dagilim = rezervasyonDeposu.SaatlikDagilimGetir(baslangic, bitis);
            var iptalDagilim = rezervasyonDeposu.SaatlikIptalGetir(baslangic, bitis);
            int aktifMasa = masaDeposu.AktifMasaSayisi();

            int garson = personelHesapla.GarsonSayisiHesapla(ozet.ToplamMusteri);
            int komi = personelHesapla.KomiSayisiHesapla(garson);

            return Ok(new
            {
                ToplamRezervasyon = ozet.ToplamRez,
                ToplamMusteri = ozet.ToplamMusteri,
                IptalEdilen = ozet.IptalEdilen,
                AktifMasa = aktifMasa,
                GerekliGarson = garson,
                GerekliKomi = komi,
                GerekliKarsilama = personelHesapla.MinimumKarsilamaPersoneli,
                GerekliKasa = personelHesapla.MinimumKasaPersoneli,               
                SaatlikDagilim = dagilim.Select(d => new { Saat = d.Saat, Sayi = d.Sayi }),
                SaatlikIptaller = iptalDagilim.Select(d => new { Saat = d.Saat, Sayi = d.Sayi })
            });
        }
        [HttpGet("kaynak-raporu")]
        public IActionResult KaynakRaporu(DateTime baslangic, DateTime bitis)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var liste = rezervasyonDeposu.KaynakRaporu(baslangic, bitis);

            int toplamRez = 0;

            foreach (var k in liste)
            {
                toplamRez = toplamRez + k.RezervasyonSayisi;
            }

            return Ok(new
            {
                toplamRezervasyon = toplamRez,
                satirlar = liste.Select(k => new
                {
                    kaynak = k.Kaynak,
                    rezervasyonSayisi = k.RezervasyonSayisi,
                    musteriSayisi = k.MusteriSayisi,
                    iptalSayisi = k.IptalSayisi,
                    iptalOrani = k.RezervasyonSayisi > 0
                        ? Math.Round((decimal)k.IptalSayisi / k.RezervasyonSayisi * 100, 1)
                        : 0,
                    pay = toplamRez > 0
                        ? Math.Round((decimal)k.RezervasyonSayisi / toplamRez * 100, 1)
                        : 0
                })
            });
        }
        [HttpPost("arsivle")]
        [YetkiKontrol("Admin")]
        public IActionResult Arsivle(int gunSayisi = 365)
        {
            if (gunSayisi < 30)
            {
                return BadRequest("Arşivleme sınırı en az 30 gün olmalıdır.");
            }

            int adet = rezervasyonDeposu.Arsivle(gunSayisi);

            audit.Yaz("Arsivleme", "Rezervasyon", "Toplu İşlem",
                gunSayisi + " günden eski " + adet + " kayıt arşive taşındı.");

            return Ok(new { arsivlenen = adet });
        }

    }
}