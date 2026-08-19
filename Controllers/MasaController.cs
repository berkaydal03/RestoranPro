using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Altyapi;
using RestoranAPI.Depolar;
using RestoranAPI.Models;
using RestoranAPI.Servisler;
using System.Collections.Generic;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/masalar")]
    [YetkiKontrol("Admin", "Kasiyer", "Muhasebe")]
    public class MasaController : ControllerBase
    {
        private AuditServisi audit;
        private MasaDeposu masaDeposu;
        private RezervasyonDeposu rezervasyonDeposu;
        private MasaAtamaBotu masaAtama;

        public MasaController(MasaDeposu gelenDepo, RezervasyonDeposu gelenRezDepo, MasaAtamaBotu gelenAtama, AuditServisi gelenAudit)
        {
            masaDeposu = gelenDepo;
            rezervasyonDeposu = gelenRezDepo;
            masaAtama = gelenAtama;
            audit = gelenAudit;
        }

        [HttpGet]
        public IActionResult TumMasalar()
        {
            return Ok(masaDeposu.TumunuGetir());
        }

        [HttpGet("uygun")]      
        public IActionResult UygunMasalar(DateTime zaman, int kisiSayisi)
        {
            if (zaman == default || zaman.Year < 2000)
            {
                return BadRequest("Geçerli bir tarih ve saat seçmelisiniz.");
            }
            if (kisiSayisi <= 0)
            {
                return BadRequest("Kişi sayısı 0'dan büyük olmalıdır.");
            }

            var uygunlar = masaDeposu.UygunMasalariGetir(kisiSayisi, zaman, null);
            return Ok(uygunlar);
        }
        [HttpGet("durum")]
        public IActionResult MasaDurumlari([FromServices] AdisyonDeposu adisyonDeposu)
        {
            var masalar = masaDeposu.TumunuGetir();
            var acikAdisyonlar = adisyonDeposu.AcikAdisyonlar();

            var masaAdisyonEsleme = new Dictionary<string, Adisyon>();

            foreach (var adisyon in acikAdisyonlar)
            {
                var bilgi = adisyonDeposu.AdisyonMasalari(adisyon.AdisyonNo);
                adisyon.BagliMasalar = bilgi.Masalar;
                adisyon.ToplamKapasite = bilgi.ToplamKapasite;

                foreach (var mNo in bilgi.Masalar)
                {
                    if (!masaAdisyonEsleme.ContainsKey(mNo))
                    {
                        masaAdisyonEsleme.Add(mNo, adisyon);
                    }
                }
            }

            var sonuc = masalar.Select(m =>
            {
                Adisyon adisyon = masaAdisyonEsleme.ContainsKey(m.MasaNo)
                    ? masaAdisyonEsleme[m.MasaNo]
                    : null;

                bool anaMasaMi = adisyon != null && adisyon.MasaNo == m.MasaNo;
                bool birlesikMi = adisyon != null && adisyon.BagliMasalar != null && adisyon.BagliMasalar.Count > 1;

                return new
                {
                    masaNo = m.MasaNo,
                    kapasite = m.Kapasite,
                    mekan = m.Mekan.ToString(),
                    aktiflik = m.Aktiflik,
                    dolu = adisyon != null,
                    adisyonNo = adisyon?.AdisyonNo,
                    kisiSayisi = adisyon?.KisiSayisi ?? 0,
                    gecenDakika = adisyon?.GecenDakika ?? 0,
                    toplamTutar = adisyon?.ToplamTutar ?? 0,
                    kalanTutar = adisyon?.KalanTutar ?? 0,
                    musteriAdi = adisyon?.MusteriAdi,
                    birlesikMi = birlesikMi,
                    anaMasaMi = anaMasaMi,
                    bagliMasalar = adisyon?.BagliMasalar,
                    toplamKapasite = adisyon?.ToplamKapasite ?? m.Kapasite
                };
            }).ToList();

            return Ok(sonuc);
        }
        [HttpGet("alternatif-saatler")]
        public IActionResult AlternatifSaatler(DateTime zaman, int kisiSayisi, int adet = 4)
        {
            if (zaman == default || zaman.Year < 2000)
            {
                return BadRequest("Geçerli bir tarih ve saat seçmelisiniz.");
            }
            if (kisiSayisi <= 0)
            {
                return BadRequest("Kişi sayısı 0'dan büyük olmalıdır.");
            }

            var saatler = masaDeposu.AlternatifSaatBul(kisiSayisi, zaman, adet);

            return Ok(saatler.Select(s => new
            {
                zaman = s,
                gosterim = s.ToString("HH:mm")
            }));
        }

        [HttpPost]
        public IActionResult MasaEkle(Masa yeniMasa)
        {
            if (masaDeposu.NumaraVarMi(yeniMasa.MasaNo))
            {
                return BadRequest("Bu masa numarası zaten mevcut.");
            }

            if (yeniMasa.Kapasite <= 0)
            {
                return BadRequest("Kapasite 0'dan büyük olmalıdır.");
            }

            masaDeposu.Ekle(yeniMasa);
            audit.Yaz("Ekleme", "Masa", yeniMasa.MasaNo,
    yeniMasa.Kapasite + " kişilik, " + yeniMasa.Mekan + " bölümünde masa eklendi.");
            return Ok(yeniMasa);
        }

        [HttpPut("{masaNo}")]
        public IActionResult MasaGuncelle(string masaNo, MasaGuncelleIstek istek)
        {
            Masa masa = masaDeposu.NumaraylaBul(masaNo);

            if (masa == null)
            {
                return NotFound("Bu numarada bir masa bulunamadı.");
            }

            if (istek.Kapasite <= 0)
            {
                return BadRequest("Kapasite 0'dan büyük olmalıdır.");
            }

            if (masa.Aktiflik && !istek.Aktiflik && masaDeposu.GelecekRezervasyonuVarMi(masaNo))
            {
                return Conflict("Bu masanın gelecek tarihli rezervasyonları var, pasife alınamaz.");
            }

          
            int eskiKapasite = masa.Kapasite;
            var eskiMekan = masa.Mekan;
            bool eskiAktiflik = masa.Aktiflik;

     
            masa.Kapasite = istek.Kapasite;
            masa.Mekan = istek.Mekan;
            masa.Aktiflik = istek.Aktiflik;

          
            masaDeposu.MasaGuncelle(masa);

          
            audit.Yaz("Guncelleme", "Masa", masaNo,
                "Kapasite: " + eskiKapasite + " → " + masa.Kapasite +
                ", Bölüm: " + eskiMekan + " → " + masa.Mekan +
                ", Durum: " + (eskiAktiflik ? "Aktif" : "Pasif") + " → " + (masa.Aktiflik ? "Aktif" : "Pasif"));

            return Ok(masa);
        }
    }
}