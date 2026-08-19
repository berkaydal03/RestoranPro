using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;
using RestoranAPI.Altyapi;
using System.Linq;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/finans")]
    [YetkiKontrol("Admin", "Muhasebe")]
    public class FinansController : ControllerBase
    {
        private GiderDeposu giderDeposu;
        private AdisyonDeposu adisyonDeposu;
        private AuditServisi audit;

        public FinansController(GiderDeposu gelenGiderDepo, AdisyonDeposu gelenAdisyonDepo, AuditServisi gelenAudit)
        {
            giderDeposu = gelenGiderDepo;
            adisyonDeposu = gelenAdisyonDepo;
            audit = gelenAudit;
        }

        private string AktifKullanici()
        {
            return HttpContext.Session.GetString("KullaniciAdi");
        }

        [HttpGet("giderler")]
        public IActionResult Giderler(DateTime? baslangic, DateTime? bitis, GiderKategorisi? kategori, int sayfa = 1, int sayfaBoyutu = 50)
        {
            if (sayfa < 1)
            {
                sayfa = 1;
            }

            if (sayfaBoyutu < 1 || sayfaBoyutu > 200)
            {
                sayfaBoyutu = 50;
            }

            var sonuc = giderDeposu.SayfaliGetir(baslangic, bitis, kategori, sayfa, sayfaBoyutu);

            return Ok(new
            {
                kayitlar = sonuc.Kayitlar,
                toplamAdet = sonuc.ToplamAdet,
                sayfa = sayfa,
                sayfaBoyutu = sayfaBoyutu,
                toplamSayfa = (int)Math.Ceiling(sonuc.ToplamAdet / (double)sayfaBoyutu)
            });
        }

        [HttpPost("giderler")]
        public IActionResult GiderEkle(GiderEkleIstek istek)
        {
            if (istek.Tarih == default || istek.Tarih.Year < 2000)
            {
                return BadRequest("Geçerli bir tarih seçmelisiniz.");
            }

            if (istek.Tutar <= 0)
            {
                return BadRequest("Tutar 0'dan büyük olmalıdır.");
            }

            var gider = new Gider
            {
                Tarih = istek.Tarih,
                Kategori = istek.Kategori,
                Tutar = istek.Tutar,
                Aciklama = istek.Aciklama,
                TekrarEden = istek.TekrarEden,
                KaydedenKullanici = AktifKullanici()
            };

            int yeniId = giderDeposu.Ekle(gider);

            audit.Yaz("Ekleme", "Gider", yeniId.ToString(),
                istek.Kategori + " · " + istek.Tutar.ToString("0.00") + " ₺ · " +
                istek.Tarih.ToString("dd.MM.yyyy"));

            return Ok(new { giderId = yeniId });
        }

        [HttpDelete("giderler/{giderId}")]
        public IActionResult GiderSil(int giderId)
        {
            bool silindi = giderDeposu.Sil(giderId);

            if (!silindi)
            {
                return NotFound("Gider kaydı bulunamadı.");
            }

            audit.Yaz("Silme", "Gider", giderId.ToString(), "Gider kaydı silindi.");

            return Ok("Gider silindi.");
        }

        [HttpGet("kar-zarar")]
        public IActionResult KarZarar(DateTime baslangic, DateTime bitis)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var satis = adisyonDeposu.CiroVeMaliyet(baslangic, bitis);
            var gider = giderDeposu.AralikOzeti(baslangic, bitis);

            decimal brutKar = satis.Ciro - satis.MalzemeMaliyeti;
            decimal netKar = brutKar - gider.Toplam;

            decimal brutMarj = satis.Ciro > 0 ? Math.Round((brutKar / satis.Ciro) * 100, 1) : 0;
            decimal netMarj = satis.Ciro > 0 ? Math.Round((netKar / satis.Ciro) * 100, 1) : 0;

            int gunSayisi = (bitis.Date - baslangic.Date).Days + 1;

            return Ok(new
            {
                baslangic = baslangic.ToString("yyyy-MM-dd"),
                bitis = bitis.ToString("yyyy-MM-dd"),
                gunSayisi = gunSayisi,

                ciro = satis.Ciro,
                malzemeMaliyeti = Math.Round(satis.MalzemeMaliyeti, 2),
                brutKar = Math.Round(brutKar, 2),
                brutMarj = brutMarj,

                toplamGider = gider.Toplam,
                netKar = Math.Round(netKar, 2),
                netMarj = netMarj,

                adisyonSayisi = satis.AdisyonSayisi,
                musteriSayisi = satis.MusteriSayisi,
                ortalamaFis = satis.AdisyonSayisi > 0
                    ? Math.Round(satis.Ciro / satis.AdisyonSayisi, 2)
                    : 0,
                gunlukOrtalamaCiro = gunSayisi > 0
                    ? Math.Round(satis.Ciro / gunSayisi, 2)
                    : 0,

                giderDagilimi = gider.Dagilim.Select(d => new
                {
                    kategori = d.Kategori,
                    tutar = d.Tutar,
                    oran = gider.Toplam > 0
                        ? Math.Round((d.Tutar / gider.Toplam) * 100, 1)
                        : 0
                })
            });
        }

        [HttpGet("ciro-trendi")]
        public IActionResult CiroTrendi(DateTime baslangic, DateTime bitis)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var trend = adisyonDeposu.GunlukCiroTrendi(baslangic, bitis);

            return Ok(trend.Select(t => new
            {
                tarih = t.Tarih.ToString("yyyy-MM-dd"),
                gosterim = t.Tarih.ToString("dd.MM"),
                ciro = t.Ciro,
                adisyonSayisi = t.AdisyonSayisi
            }));
        }
    }
}