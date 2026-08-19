using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Altyapi;
using RestoranAPI.Models;
using RestoranAPI.Servisler;
using RestoranAPI.Servisler.Kazima;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/ice-aktarim")]
    [YetkiKontrol("Admin")]
    public class IceAktarimController : ControllerBase
    {
        private MenuKesifServisi kesifServisi;
        private MenuKazimaServisi kazimaServisi;
        private MenuIceAktarimServisi aktarimServisi;
        private AuditServisi audit;

        public IceAktarimController(MenuKesifServisi gelenKesif, MenuKazimaServisi gelenKazima, MenuIceAktarimServisi gelenAktarim, AuditServisi gelenAudit)
        {
            kesifServisi = gelenKesif;
            kazimaServisi = gelenKazima;
            aktarimServisi = gelenAktarim;
            audit = gelenAudit;
        }

        [HttpGet("ayarlar")]
        public IActionResult Ayarlar()
        {
            var a = kesifServisi.AyarlariGetir();

            return Ok(new
            {
                etkin = a.Etkin,
                hedefAdresTanimli = !string.IsNullOrWhiteSpace(a.HedefAdres),
                gezinmeAdimSayisi = a.GezinmeAdimlari == null ? 0 : a.GezinmeAdimlari.Count,
                tarayiciGorunur = a.TarayiciGorunur,
                ciktiKlasoru = a.CiktiKlasoru,
                saglayicilar = kazimaServisi.SaglayiciAdlari()
            });
        }

        [HttpPost("kesif")]
        public async Task<IActionResult> Kesif(string? hedefAdres)
        {
            var sonuc = await kesifServisi.KesifYap(hedefAdres);

            if (!sonuc.Basarili)
            {
                return BadRequest(sonuc.Mesaj);
            }

            audit.Yaz("Kesif", "MenuIceAktarim", "-", "Menü keşfi çalıştırıldı.");

            return Ok(sonuc);
        }


        [HttpPost("cek")]
        public async Task<IActionResult> Cek(string? hedefAdres, string dil = "tr",bool porsiyonlariAyir = true, string paraBirimi = "TRY")
        {
            var baglam = new KazimaBaglami
            {
                Dil = dil,
                ParaBirimi = paraBirimi,
                PorsiyonlariAyir = porsiyonlariAyir
            };

            var sonuc = await kazimaServisi.Kazi(hedefAdres, baglam);

            if (!sonuc.Basarili)
            {
                return BadRequest(new { mesaj = sonuc.Mesaj, rapor = sonuc.Rapor });
            }

            audit.Yaz("Kesif", "MenuIceAktarim", sonuc.SaglayiciAdi,
                sonuc.Urunler.Count + " satır çekildi (henüz aktarılmadı).");

            return Ok(new
            {
                basarili = sonuc.Basarili,
                mesaj = sonuc.Mesaj,
                saglayici = sonuc.SaglayiciAdi,
                rapor = sonuc.Rapor,
                satirSayisi = sonuc.Urunler.Count,
                fiyatliSatirSayisi = sonuc.Urunler.Count(u => u.Fiyat.HasValue && u.Fiyat.Value > 0),
                kategoriler = sonuc.Urunler
                    .Where(u => !string.IsNullOrWhiteSpace(u.Kategori))
                    .Select(u => u.Kategori)
                    .Distinct()
                    .OrderBy(k => k)
                    .ToList(),
                urunler = sonuc.Urunler
            });
        }

        [HttpPost("aktar")]
        public IActionResult Aktar(IceAktarimIstek istek)
        {
            if (istek.Urunler == null || istek.Urunler.Count == 0)
            {
                return BadRequest("Aktarılacak ürün listesi boş.");
            }

            var sonuc = aktarimServisi.Aktar(istek);

            audit.Yaz("Ekleme", "MenuUrun", "Toplu",
                sonuc.Eklenen + " ürün içe aktarıldı, " + sonuc.Atlanan + " atlandı, " + sonuc.Hatali + " hatalı.");

            return Ok(sonuc);
        }
    }
}