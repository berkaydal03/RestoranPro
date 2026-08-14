using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;
using System.Linq;
namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/raporlar")]
    public class RaporController : ControllerBase
    {
        private RezervasyonDeposu rezervasyonDeposu;
        private PersonelHesaplamaBotu personelHesapla;
        private MasaDeposu masaDeposu;

        public RaporController(RezervasyonDeposu gelenDepo, PersonelHesaplamaBotu gelenHesapla, MasaDeposu gelenMasaDepo)
        {
            rezervasyonDeposu = gelenDepo;
            personelHesapla = gelenHesapla;
            masaDeposu = gelenMasaDepo;
        }

        [HttpGet("personel-ihtiyaci")]
        public IActionResult PersonelIhtiyaci(DateTime baslangic, DateTime bitis)
        {
            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            int toplamRez = personelHesapla.KacRezervasyonVar(rezervasyonDeposu.TumunuGetir(), baslangic, bitis);
            int toplamMusteri = personelHesapla.MusteriSayisiHesapla(rezervasyonDeposu.TumunuGetir(), baslangic, bitis);
            int garson = personelHesapla.GarsonSayisiHesapla(toplamMusteri);
            int komi = personelHesapla.KomiSayisiHesapla(garson);

            return Ok(new
            {
                ToplamRezervasyon = toplamRez,
                ToplamMusteri = toplamMusteri,
                GerekliGarson = garson,
                GerekliKomi = komi,
                GerekliKarsilama = personelHesapla.MinimumKarsilamaPersoneli,
                GerekliKasa = personelHesapla.MinimumKasaPersoneli
            });
        }

        [HttpGet("gunluk-ozet")]
        public IActionResult GunlukOzet(DateTime baslangic, DateTime bitis)
        {
            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var tumRezervasyonlar = rezervasyonDeposu.TumunuGetir();

            var filtrelenenRezervasyonlar = tumRezervasyonlar
                .Where(r => r.RezZaman.Date >= baslangic.Date && r.RezZaman.Date <= bitis.Date)
                .ToList();

            int toplamRez = filtrelenenRezervasyonlar.Count(r => r.RezDurum != Durum.IptalEdildi);
            int toplamMusteri = filtrelenenRezervasyonlar.Where(r => r.RezDurum != Durum.IptalEdildi).Sum(r => r.KisiSayisi);
            int iptalSayisi = filtrelenenRezervasyonlar.Count(r => r.RezDurum == Durum.IptalEdildi);
            int aktifMasa = masaDeposu.TumunuGetir().Count(m => m.Aktiflik);

            int garson = personelHesapla.GarsonSayisiHesapla(toplamMusteri);
            int komi = personelHesapla.KomiSayisiHesapla(garson);

          
            var saatlikDagilim = filtrelenenRezervasyonlar
                .Where(r => r.RezDurum != Durum.IptalEdildi)
                .GroupBy(r => r.RezZaman.Hour)
                .Select(g => new { Saat = g.Key, Sayi = g.Count() })
                .OrderBy(x => x.Saat)
                .ToList();

           
            var saatlikIptaller = filtrelenenRezervasyonlar
                .Where(r => r.RezDurum == Durum.IptalEdildi)
                .GroupBy(r => r.RezZaman.Hour)
                .Select(g => new { Saat = g.Key, Sayi = g.Count() })
                .OrderBy(x => x.Saat)
                .ToList();

            return Ok(new
            {
                ToplamRezervasyon = toplamRez,
                ToplamMusteri = toplamMusteri,
                IptalEdilen = iptalSayisi,
                AktifMasa = aktifMasa,
                GerekliGarson = garson,
                GerekliKomi = komi,
                GerekliKarsilama = personelHesapla.MinimumKarsilamaPersoneli,
                GerekliKasa = personelHesapla.MinimumKasaPersoneli,
                SaatlikDagilim = saatlikDagilim,
                SaatlikIptaller = saatlikIptaller 
            });
        }
    }
}