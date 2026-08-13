using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/masalar")]
    public class MasaController : ControllerBase
    {
        private MasaDeposu masaDeposu;
        private RezervasyonDeposu rezervasyonDeposu;
        private MasaAtamaBotu masaAtama;

        public MasaController(MasaDeposu gelenDepo, RezervasyonDeposu gelenRezDepo, MasaAtamaBotu gelenAtama)
        {
            masaDeposu = gelenDepo;
            rezervasyonDeposu = gelenRezDepo;
            masaAtama = gelenAtama;
        }

        [HttpGet]
        public IActionResult TumMasalar()
        {
            return Ok(masaDeposu.TumunuGetir());
        }

        [HttpGet("uygun")]
        public IActionResult UygunMasalar(DateTime zaman, int kisiSayisi)
        {
            if (kisiSayisi <= 0)
            {
                return BadRequest("Kişi sayısı 0'dan büyük olmalıdır.");
            }

            var uygunlar = masaAtama.UygunOlanMasalariGetir(
                masaDeposu.TumunuGetir(),
                rezervasyonDeposu.TumunuGetir(),
                kisiSayisi,
                zaman);

            return Ok(uygunlar);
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

            masa.Kapasite = istek.Kapasite;
            masa.Mekan = istek.Mekan;
            masa.Aktiflik = istek.Aktiflik;

            masaDeposu.MasaGuncelle(masa);

            return Ok(masa);
        }
    }
}