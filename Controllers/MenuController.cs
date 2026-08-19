using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;
using RestoranAPI.Altyapi;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/menu")]
    [YetkiKontrol("Admin", "Muhasebe", "Kasiyer")]
    public class MenuController : ControllerBase
    {
        private MenuDeposu menuDeposu;
        private StokDeposu stokDeposu;
        private AuditServisi audit;

        public MenuController(MenuDeposu gelenDepo, StokDeposu gelenStokDepo, AuditServisi gelenAudit)
        {
            menuDeposu = gelenDepo;
            stokDeposu = gelenStokDepo;
            audit = gelenAudit;
        }

        [HttpGet("urunler")]
        public IActionResult Urunler(MenuKategorisi? kategori, string? arama, int sayfa = 1, int sayfaBoyutu = 50)
        {
            if (sayfa < 1)
            {
                sayfa = 1;
            }

            if (sayfaBoyutu < 1 || sayfaBoyutu > 200)
            {
                sayfaBoyutu = 50;
            }

            var sonuc = menuDeposu.SayfaliGetir(kategori, arama, sayfa, sayfaBoyutu);

            return Ok(new
            {
                kayitlar = sonuc.Kayitlar,
                toplamAdet = sonuc.ToplamAdet,
                sayfa = sayfa,
                sayfaBoyutu = sayfaBoyutu,
                toplamSayfa = (int)Math.Ceiling(sonuc.ToplamAdet / (double)sayfaBoyutu)
            });
        }

        [HttpGet("urunler/{menuKodu}")]
        public IActionResult UrunDetay(string menuKodu)
        {
            var menu = menuDeposu.KodlaBul(menuKodu);

            if (menu == null)
            {
                return NotFound("Bu kodda bir menü ürünü bulunamadı.");
            }

            return Ok(menu);
        }

        [HttpPost("urunler")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult MenuEkle(MenuUrunEkleIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.MenuKodu))
            {
                return BadRequest("Menü kodu boş olamaz.");
            }

            if (string.IsNullOrWhiteSpace(istek.Ad))
            {
                return BadRequest("Ürün adı boş olamaz.");
            }

            if (istek.SatisFiyati <= 0)
            {
                return BadRequest("Satış fiyatı 0'dan büyük olmalıdır.");
            }

            if (istek.HazirlamaSuresi.HasValue && istek.HazirlamaSuresi.Value < 0)
            {
                return BadRequest("Hazırlama süresi negatif olamaz.");
            }

            if (menuDeposu.KodVarMi(istek.MenuKodu))
            {
                return BadRequest("Bu menü kodu zaten kullanılıyor.");
            }

            var menu = new MenuUrun
            {
                MenuKodu = istek.MenuKodu,
                Ad = istek.Ad,
                Kategori = istek.Kategori,
                SatisFiyati = istek.SatisFiyati,
                Aciklama = istek.Aciklama,
                HazirlamaSuresi = istek.HazirlamaSuresi
            };

            menuDeposu.MenuEkle(menu);

            audit.Yaz("Ekleme", "MenuUrun", istek.MenuKodu,
                istek.Ad + " · " + istek.SatisFiyati.ToString("0.00") + " ₺ · " + istek.Kategori);

            return Ok(menuDeposu.KodlaBul(istek.MenuKodu));
        }

        [HttpPut("urunler/{menuKodu}")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult MenuGuncelle(string menuKodu, MenuUrunGuncelleIstek istek)
        {
            var mevcut = menuDeposu.KodlaBul(menuKodu);

            if (mevcut == null)
            {
                return NotFound("Bu kodda bir menü ürünü bulunamadı.");
            }

            if (string.IsNullOrWhiteSpace(istek.Ad))
            {
                return BadRequest("Ürün adı boş olamaz.");
            }

            if (istek.SatisFiyati <= 0)
            {
                return BadRequest("Satış fiyatı 0'dan büyük olmalıdır.");
            }

            menuDeposu.MenuGuncelle(menuKodu, istek);

            audit.Yaz("Guncelleme", "MenuUrun", menuKodu,
                "Ad: " + mevcut.Ad + " → " + istek.Ad +
                ", Fiyat: " + mevcut.SatisFiyati.ToString("0.00") + " → " + istek.SatisFiyati.ToString("0.00") +
                ", Durum: " + (mevcut.Aktiflik ? "Aktif" : "Pasif") + " → " + (istek.Aktiflik ? "Aktif" : "Pasif"));

            return Ok(menuDeposu.KodlaBul(menuKodu));
        }

        [HttpGet("urunler/{menuKodu}/recete")]
        public IActionResult Recete(string menuKodu)
        {
            var menu = menuDeposu.KodlaBul(menuKodu);

            if (menu == null)
            {
                return NotFound("Bu kodda bir menü ürünü bulunamadı.");
            }

            var satirlar = menuDeposu.ReceteGetir(menuKodu);
            int maksimum = menuDeposu.MaksimumUretilebilir(menuKodu);

            decimal toplamMaliyet = 0;
            foreach (var s in satirlar)
            {
                toplamMaliyet = toplamMaliyet + s.SatirMaliyeti;
            }

            return Ok(new
            {
                menuKodu = menu.MenuKodu,
                menuAdi = menu.Ad,
                satisFiyati = menu.SatisFiyati,
                toplamMaliyet = Math.Round(toplamMaliyet, 2),
                karTutari = Math.Round(menu.SatisFiyati - toplamMaliyet, 2),
                karMarji = menu.KarMarji,
                maksimumUretilebilir = maksimum,
                satirlar = satirlar
            });
        }

        [HttpPut("urunler/{menuKodu}/recete")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult ReceteKaydet(string menuKodu, ReceteKaydetIstek istek)
        {
            var menu = menuDeposu.KodlaBul(menuKodu);

            if (menu == null)
            {
                return NotFound("Bu kodda bir menü ürünü bulunamadı.");
            }

            if (istek.Malzemeler == null)
            {
                return BadRequest("Malzeme listesi gönderilmedi.");
            }

            var kodlar = new List<string>();

            foreach (var m in istek.Malzemeler)
            {
                if (string.IsNullOrWhiteSpace(m.UrunKodu))
                {
                    return BadRequest("Malzeme kodu boş olamaz.");
                }

                if (m.Miktar <= 0)
                {
                    return BadRequest(m.UrunKodu + " için miktar 0'dan büyük olmalıdır.");
                }

                if (kodlar.Contains(m.UrunKodu))
                {
                    return BadRequest(m.UrunKodu + " listede birden fazla kez var.");
                }

                var stokUrun = stokDeposu.KodlaBul(m.UrunKodu);

                if (stokUrun == null)
                {
                    return BadRequest(m.UrunKodu + " kodlu stok ürünü bulunamadı.");
                }

                bool tamSayiBirim = stokUrun.Birim == Birim.Adet
                                    || stokUrun.Birim == Birim.Paket
                                    || stokUrun.Birim == Birim.Kutu;

                if (tamSayiBirim && m.Miktar != Math.Floor(m.Miktar))
                {
                    return BadRequest(stokUrun.UrunAdi + " (" + stokUrun.Birim + ") için ondalık miktar girilemez. Tam sayı giriniz.");
                }

                kodlar.Add(m.UrunKodu);
            }

            try
            {
                menuDeposu.ReceteKaydet(menuKodu, istek.Malzemeler);
            }
            catch (InvalidOperationException hata)
            {
                return BadRequest(hata.Message);
            }

            audit.Yaz("Guncelleme", "Recete", menuKodu,
                menu.Ad + " reçetesi kaydedildi. " + istek.Malzemeler.Count + " malzeme.");

            var guncel = menuDeposu.KodlaBul(menuKodu);

            return Ok(new
            {
                mesaj = "Reçete kaydedildi.",
                maliyet = guncel.Maliyet,
                karMarji = guncel.KarMarji
            });
        }

        [HttpGet("urunler/{menuKodu}/uretim-ihtiyaci")]
        public IActionResult UretimIhtiyaci(string menuKodu, int porsiyon = 1)
        {
            if (porsiyon < 1)
            {
                return BadRequest("Porsiyon sayısı en az 1 olmalıdır.");
            }

            var menu = menuDeposu.KodlaBul(menuKodu);

            if (menu == null)
            {
                return NotFound("Bu kodda bir menü ürünü bulunamadı.");
            }

            var liste = menuDeposu.UretimIhtiyaci(menuKodu, porsiyon);

            if (liste.Count == 0)
            {
                return BadRequest("Bu ürünün reçetesi tanımlanmamış.");
            }

            var satirlar = liste.Select(s => new
            {
                urunKodu = s.UrunKodu,
                urunAdi = s.UrunAdi,
                birim = s.Birim,
                gerekliMiktar = Math.Round(s.GerekliMiktar, 3),
                mevcutMiktar = s.MevcutMiktar,
                eksikMiktar = s.GerekliMiktar > s.MevcutMiktar
                    ? Math.Round(s.GerekliMiktar - s.MevcutMiktar, 3)
                    : 0,
                yeterliMi = s.MevcutMiktar >= s.GerekliMiktar
            }).ToList();

            return Ok(new
            {
                menuKodu = menuKodu,
                menuAdi = menu.Ad,
                porsiyon = porsiyon,
                uretilebilirMi = satirlar.All(s => s.yeterliMi),
                maksimumUretilebilir = menuDeposu.MaksimumUretilebilir(menuKodu),
                satirlar = satirlar
            });
        }

        [HttpGet("maliyet-analizi")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult MaliyetAnalizi()
        {
            var sonuc = menuDeposu.SayfaliGetir(null, null, 1, 200);

            var receteliler = sonuc.Kayitlar.Where(m => m.MalzemeSayisi > 0).ToList();

            if (receteliler.Count == 0)
            {
                return Ok(new
                {
                    veriVar = false,
                    mesaj = "Reçetesi tanımlı menü ürünü bulunmuyor.",
                    satirlar = new List<object>()
                });
            }

            var satirlar = receteliler
                .Select(m => new
                {
                    menuKodu = m.MenuKodu,
                    ad = m.Ad,
                    kategori = m.Kategori.ToString(),
                    satisFiyati = m.SatisFiyati,
                    maliyet = Math.Round(m.Maliyet, 2),
                    karTutari = Math.Round(m.SatisFiyati - m.Maliyet, 2),
                    karMarji = m.KarMarji,
                    stokYeterli = m.StokYeterli
                })
                .OrderBy(m => m.karMarji)
                .ToList();

            return Ok(new
            {
                veriVar = true,
                mesaj = (string)null,
                toplamUrun = satirlar.Count,
                ortalamaKarMarji = Math.Round(satirlar.Average(s => s.karMarji), 1),
                zararliUrunSayisi = satirlar.Count(s => s.karTutari < 0),
                satirlar = satirlar
            });
        }
        [HttpPost("uretim-plani")]
        public IActionResult UretimPlani(UretimPlaniIstek istek)
        {
            if (istek.Kalemler == null || istek.Kalemler.Count == 0)
            {
                return BadRequest("Üretim planı boş olamaz.");
            }

            var plan = new Dictionary<string, int>();

            foreach (var kalem in istek.Kalemler)
            {
                if (string.IsNullOrWhiteSpace(kalem.MenuKodu))
                {
                    return BadRequest("Menü kodu boş olamaz.");
                }

                if (kalem.Porsiyon < 1)
                {
                    return BadRequest(kalem.MenuKodu + " için porsiyon en az 1 olmalıdır.");
                }

                if (plan.ContainsKey(kalem.MenuKodu))
                {
                    return BadRequest(kalem.MenuKodu + " listede birden fazla kez var.");
                }

                plan.Add(kalem.MenuKodu, kalem.Porsiyon);
            }

            var liste = menuDeposu.TopluUretimIhtiyaci(plan);

            if (liste.Count == 0)
            {
                return BadRequest("Seçilen ürünlerin reçetesi tanımlanmamış.");
            }

            decimal toplamMaliyet = 0;

            var satirlar = liste.Select(s =>
            {
                decimal eksik = s.GerekliMiktar > s.MevcutMiktar ? s.GerekliMiktar - s.MevcutMiktar : 0;
                decimal satirMaliyet = s.GerekliMiktar * (s.BirimFiyat ?? 0);
                toplamMaliyet = toplamMaliyet + satirMaliyet;

                return new
                {
                    urunKodu = s.UrunKodu,
                    urunAdi = s.UrunAdi,
                    birim = s.Birim,
                    gerekliMiktar = Math.Round(s.GerekliMiktar, 3),
                    mevcutMiktar = s.MevcutMiktar,
                    eksikMiktar = Math.Round(eksik, 3),
                    yeterliMi = eksik == 0,
                    maliyet = Math.Round(satirMaliyet, 2)
                };
            })
            .OrderByDescending(s => s.eksikMiktar)
            .ToList();

            return Ok(new
            {
                uretilebilirMi = satirlar.All(s => s.yeterliMi),
                eksikMalzemeSayisi = satirlar.Count(s => !s.yeterliMi),
                toplamMalzemeMaliyeti = Math.Round(toplamMaliyet, 2),
                satirlar = satirlar
            });
        }
    }
}