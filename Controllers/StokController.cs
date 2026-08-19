using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Models;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;
using RestoranAPI.Altyapi;
using System.Linq;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/stok")]
    [YetkiKontrol("Admin", "Muhasebe", "Kasiyer")]
    public class StokController : ControllerBase
    {
        private StokDeposu stokDeposu;
        private RezervasyonDeposu rezervasyonDeposu;
        private AuditServisi audit;

        public StokController(StokDeposu gelenDepo, RezervasyonDeposu gelenRezDepo, AuditServisi gelenAudit)
        {
            stokDeposu = gelenDepo;
            rezervasyonDeposu = gelenRezDepo;
            audit = gelenAudit;
        }

        private string AktifKullanici()
        {
            return HttpContext.Session.GetString("KullaniciAdi");
        }

        [HttpGet("urunler")]
        public IActionResult Urunler(UrunKategorisi? kategori, bool? sadeceKritik, string? arama, int sayfa = 1, int sayfaBoyutu = 50)
        {
            if (sayfa < 1)
            {
                sayfa = 1;
            }

            if (sayfaBoyutu < 1 || sayfaBoyutu > 200)
            {
                sayfaBoyutu = 50;
            }

            var sonuc = stokDeposu.SayfaliGetir(kategori, sadeceKritik, arama, sayfa, sayfaBoyutu);

            return Ok(new
            {
                kayitlar = sonuc.Kayitlar,
                toplamAdet = sonuc.ToplamAdet,
                sayfa = sayfa,
                sayfaBoyutu = sayfaBoyutu,
                toplamSayfa = (int)Math.Ceiling(sonuc.ToplamAdet / (double)sayfaBoyutu)
            });
        }

        [HttpGet("urunler/{urunKodu}")]
        public IActionResult UrunDetay(string urunKodu)
        {
            var urun = stokDeposu.KodlaBul(urunKodu);

            if (urun == null)
            {
                return NotFound("Bu kodda bir ürün bulunamadı.");
            }

            return Ok(urun);
        }

        [HttpPost("urunler")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult UrunEkle(UrunEkleIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.UrunKodu))
            {
                return BadRequest("Ürün kodu boş olamaz.");
            }

            if (string.IsNullOrWhiteSpace(istek.UrunAdi))
            {
                return BadRequest("Ürün adı boş olamaz.");
            }

            if (istek.BaslangicMiktari < 0)
            {
                return BadRequest("Başlangıç miktarı negatif olamaz.");
            }

            if (istek.KritikSeviye < 0)
            {
                return BadRequest("Kritik seviye negatif olamaz.");
            }
            if (TamSayiBirimMi(istek.Birim) && !TamSayiMi(istek.BaslangicMiktari))
            {
                return BadRequest(istek.Birim + " biriminde ondalık miktar girilemez. Tam sayı giriniz.");
            }

            if (TamSayiBirimMi(istek.Birim) && !TamSayiMi(istek.KritikSeviye))
            {
                return BadRequest(istek.Birim + " biriminde kritik seviye tam sayı olmalıdır.");
            }
            if (istek.BirimFiyat.HasValue && istek.BirimFiyat.Value < 0)
            {
                return BadRequest("Birim fiyat negatif olamaz.");
            }

            if (stokDeposu.KodVarMi(istek.UrunKodu))
            {
                return BadRequest("Bu ürün kodu zaten kullanılıyor.");
            }

            var urun = new Urun
            {
                UrunKodu = istek.UrunKodu,
                UrunAdi = istek.UrunAdi,
                Kategori = istek.Kategori,
                Birim = istek.Birim,
                MevcutMiktar = istek.BaslangicMiktari,
                KritikSeviye = istek.KritikSeviye,
                BirimFiyat = istek.BirimFiyat,
                TedarikciId = istek.TedarikciId
            };

            stokDeposu.UrunEkle(urun, AktifKullanici());

            audit.Yaz("Ekleme", "Urun", istek.UrunKodu,
                istek.UrunAdi + " eklendi. Başlangıç: " + istek.BaslangicMiktari.ToString("0.##") + " " + istek.Birim);

            return Ok(urun);
        }

        [HttpPut("urunler/{urunKodu}")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult UrunGuncelle(string urunKodu, UrunGuncelleIstek istek)
        {
            var mevcut = stokDeposu.KodlaBul(urunKodu);

            if (mevcut == null)
            {
                return NotFound("Bu kodda bir ürün bulunamadı.");
            }

            if (string.IsNullOrWhiteSpace(istek.UrunAdi))
            {
                return BadRequest("Ürün adı boş olamaz.");
            }

            if (istek.KritikSeviye < 0)
            {
                return BadRequest("Kritik seviye negatif olamaz.");
            }

            stokDeposu.UrunGuncelle(urunKodu, istek);

            audit.Yaz("Guncelleme", "Urun", urunKodu,
                "Ad: " + mevcut.UrunAdi + " → " + istek.UrunAdi +
                ", Kritik seviye: " + mevcut.KritikSeviye.ToString("0.##") + " → " + istek.KritikSeviye.ToString("0.##") +
                ", Durum: " + (mevcut.Aktiflik ? "Aktif" : "Pasif") + " → " + (istek.Aktiflik ? "Aktif" : "Pasif"));

            return Ok(stokDeposu.KodlaBul(urunKodu));
        }

        [HttpPost("urunler/{urunKodu}/hareket")]
        public IActionResult HareketEkle(string urunKodu, StokHareketIstek istek)
        {
            if (istek.Miktar <= 0 && istek.HareketTipi != HareketTipi.Sayim)
            {
                return BadRequest("Miktar 0'dan büyük olmalıdır.");
            }

            if (istek.HareketTipi == HareketTipi.Sayim && istek.Miktar < 0)
            {
                return BadRequest("Sayım miktarı negatif olamaz.");
            }

            var urun = stokDeposu.KodlaBul(urunKodu);

            if (urun == null)
            {
                return NotFound("Bu kodda bir ürün bulunamadı.");
            }

            if (!urun.Aktiflik)
            {
                return BadRequest("Pasif ürünler üzerinde stok hareketi yapılamaz.");
            }

            if (TamSayiBirimMi(urun.Birim) && !TamSayiMi(istek.Miktar))
            {
                return BadRequest(urun.Birim + " biriminde ondalık miktar girilemez. Tam sayı giriniz.");
            }

            try
            {
                decimal yeniMiktar = stokDeposu.HareketUygula(
                    urunKodu, istek.HareketTipi, istek.Miktar, istek.Aciklama, AktifKullanici());

                audit.Yaz(istek.HareketTipi.ToString(), "Stok", urunKodu,
                    urun.UrunAdi + " · " + istek.Miktar.ToString("0.##") + " " + urun.Birim +
                    " · " + urun.MevcutMiktar.ToString("0.##") + " → " + yeniMiktar.ToString("0.##"));

                return Ok(new
                {
                    urunKodu = urunKodu,
                    urunAdi = urun.UrunAdi,
                    oncekiMiktar = urun.MevcutMiktar,
                    yeniMiktar = yeniMiktar,
                    kritikSeviye = urun.KritikSeviye,
                    kritikAltinda = yeniMiktar <= urun.KritikSeviye
                });
            }
            catch (InvalidOperationException hata)
            {
                return Conflict(hata.Message);
            }
        }

        [HttpGet("hareketler")]
        public IActionResult Hareketler(string? urunKodu, DateTime? baslangic, DateTime? bitis, int sayfa = 1, int sayfaBoyutu = 50)
        {
            if (sayfa < 1)
            {
                sayfa = 1;
            }

            if (sayfaBoyutu < 1 || sayfaBoyutu > 200)
            {
                sayfaBoyutu = 50;
            }

            var sonuc = stokDeposu.HareketleriGetir(urunKodu, baslangic, bitis, sayfa, sayfaBoyutu);

            return Ok(new
            {
                kayitlar = sonuc.Kayitlar,
                toplamAdet = sonuc.ToplamAdet,
                sayfa = sayfa,
                sayfaBoyutu = sayfaBoyutu,
                toplamSayfa = (int)Math.Ceiling(sonuc.ToplamAdet / (double)sayfaBoyutu)
            });
        }

        [HttpGet("kritik")]
        public IActionResult Kritik()
        {
            return Ok(stokDeposu.KritikSeviyedekiler());
        }

        [HttpGet("ozet")]
        public IActionResult Ozet()
        {
            var ozet = stokDeposu.StokOzeti();

            return Ok(new
            {
                toplamUrun = ozet.ToplamUrun,
                kritikSayisi = ozet.KritikSayisi,
                toplamDeger = ozet.ToplamDeger
            });
        }
        [HttpGet("zayi-raporu")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult ZayiRaporu(DateTime baslangic, DateTime bitis)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            var rapor = stokDeposu.ZayiRaporu(baslangic, bitis);

            return Ok(new
            {
                toplamZayiDegeri = rapor.ToplamZayiDegeri,
                detaylar = rapor.Detaylar.Select(d => new
                {
                    urunAdi = d.UrunAdi,
                    miktar = d.Miktar,
                    deger = d.Deger
                })
            });
        }
        [HttpGet("ihtiyac-tahmini")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult IhtiyacTahmini(DateTime baslangic, DateTime bitis, int gecmisGunSayisi = 30)
        {
            if (baslangic == default || bitis == default || baslangic.Year < 2000 || bitis.Year < 2000)
            {
                return BadRequest("Geçerli başlangıç ve bitiş tarihi seçmelisiniz.");
            }

            if (bitis < baslangic)
            {
                return BadRequest("Bitiş tarihi başlangıç tarihinden önce olamaz.");
            }

            if (gecmisGunSayisi < 7 || gecmisGunSayisi > 365)
            {
                gecmisGunSayisi = 30;
            }

            DateTime gecmisBitis = DateTime.Now.Date;
            DateTime gecmisBaslangic = gecmisBitis.AddDays(-gecmisGunSayisi);

            var gecmisOzet = rezervasyonDeposu.AralikDetayGetir(gecmisBaslangic, gecmisBitis);
            var gelecekOzet = rezervasyonDeposu.AralikDetayGetir(baslangic, bitis);

            if (gecmisOzet.ToplamMusteri == 0)
            {
                return Ok(new
                {
                    yeterliVeriVar = false,
                    mesaj = "Son " + gecmisGunSayisi + " günde müşteri kaydı bulunmadığı için tahmin yapılamıyor.",
                    gecmisMusteri = 0,
                    beklenenMusteri = gelecekOzet.ToplamMusteri,
                    satirlar = new List<object>()
                });
            }

            var oranlar = stokDeposu.TuketimOranlari(gecmisBaslangic, gecmisBitis, gecmisOzet.ToplamMusteri);

            if (oranlar.Count == 0)
            {
                return Ok(new
                {
                    yeterliVeriVar = false,
                    mesaj = "Son " + gecmisGunSayisi + " günde stok çıkış kaydı bulunmadığı için tahmin yapılamıyor.",
                    gecmisMusteri = gecmisOzet.ToplamMusteri,
                    beklenenMusteri = gelecekOzet.ToplamMusteri,
                    satirlar = new List<object>()
                });
            }

            var satirlar = oranlar.Select(o =>
            {
                decimal gerekli = o.KisiBasiTuketim * gelecekOzet.ToplamMusteri;
                decimal eksik = gerekli - o.MevcutMiktar;

                return new
                {
                    urunKodu = o.UrunKodu,
                    urunAdi = o.UrunAdi,
                    birim = o.Birim,
                    kisiBasiTuketim = Math.Round(o.KisiBasiTuketim, 4),
                    mevcutMiktar = o.MevcutMiktar,
                    gerekliMiktar = Math.Round(gerekli, 2),
                    eksikMiktar = eksik > 0 ? Math.Round(eksik, 2) : 0,
                    yeterliMi = eksik <= 0
                };
            })
            .OrderByDescending(s => s.eksikMiktar)
            .ToList();

            return Ok(new
            {
                yeterliVeriVar = true,
                mesaj = (string)null,
                gecmisGunSayisi = gecmisGunSayisi,
                gecmisMusteri = gecmisOzet.ToplamMusteri,
                beklenenMusteri = gelecekOzet.ToplamMusteri,
                eksikUrunSayisi = satirlar.Count(s => !s.yeterliMi),
                satirlar = satirlar
            });
        }

        [HttpGet("tedarikciler")]
        public IActionResult Tedarikciler()
        {
            return Ok(stokDeposu.TedarikcileriGetir());
        }

        [HttpPost("tedarikciler")]
        [YetkiKontrol("Admin", "Muhasebe")]
        public IActionResult TedarikciEkle(TedarikciEkleIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.Ad))
            {
                return BadRequest("Tedarikçi adı boş olamaz.");
            }

            var tedarikci = new Tedarikci
            {
                Ad = istek.Ad,
                Telefon = istek.Telefon,
                Aktiflik = true
            };

            stokDeposu.TedarikciEkle(tedarikci);
            audit.Yaz("Ekleme", "Tedarikci", istek.Ad, "Yeni tedarikçi eklendi.");

            return Ok("Tedarikçi eklendi.");
        }
        private bool TamSayiBirimMi(Birim birim)
        {
            return birim == Birim.Adet || birim == Birim.Paket || birim == Birim.Kutu;
        }

        private bool TamSayiMi(decimal deger)
        {
            return deger == Math.Floor(deger);
        }
    }
}