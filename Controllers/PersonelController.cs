using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/personeller")]
    public class PersonelController : ControllerBase
    {
        private PersonelDeposu personelDeposu;

        public PersonelController(PersonelDeposu gelenDepo)
        {
            personelDeposu = gelenDepo;
        }

        [HttpGet]
        public IActionResult TumPersoneller()
        {
            return Ok(personelDeposu.TumunuGetir());
        }

        [HttpPost]
        public IActionResult PersonelEkle(Eleman yeniPersonel)
        {
            if (personelDeposu.PersonelVarMi(yeniPersonel.PersonelNo))
            {
                return BadRequest("Bu personel numarası zaten mevcut.");
            }

            personelDeposu.Ekle(yeniPersonel);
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

            return Ok(personel);
        }
    }
}