using Microsoft.AspNetCore.Mvc;
using RestoranAPI.Altyapi;
using RestoranAPI.Depolar;
using RestoranAPI.Models;
using RestoranAPI.Servisler;

namespace RestoranAPI.Controllers
{
    [ApiController]
    [Route("api/giris")]
    public class GirisController : ControllerBase
    {

        private KullaniciDeposu kullaniciDeposu;
        private AuditServisi audit;
        private IWebHostEnvironment ortam;

        public GirisController(KullaniciDeposu gelenDepo, AuditServisi gelenAudit, IWebHostEnvironment gelenOrtam)
        {
            kullaniciDeposu = gelenDepo;
            audit = gelenAudit;
            ortam = gelenOrtam;
        }

        [HttpPost]
        [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("giris")]
        public IActionResult GirisYap(GirisIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.KullaniciAdi) || string.IsNullOrWhiteSpace(istek.Sifre))
            {
                return BadRequest("Kullanıcı adı ve şifre boş olamaz.");
            }

            Kullanici kullanici = kullaniciDeposu.AdlaBul(istek.KullaniciAdi);

            if (kullanici == null || !SifreAraci.Dogrula(istek.Sifre, kullanici.SifreHash))
            {
                return Unauthorized("Kullanıcı adı veya şifre hatalı.");
            }

            if (!kullanici.Aktiflik)
            {
                return Unauthorized("Bu kullanıcı hesabı pasif durumdadır.");
            }

            // Şifre eski tuzsuz SHA-256 biçimindeyse, doğru şifreyle giriş
            // yapıldığı bu anda düz metne erişimimiz var — özeti sessizce
            // PBKDF2'ye yükseltmek için tek fırsat bu. Kullanıcı fark etmez,
            // kimsenin şifresini sıfırlaması gerekmez.
            if (SifreAraci.YukseltilmeliMi(kullanici.SifreHash))
            {
                kullaniciDeposu.SifreOzetiGuncelle(
                    kullanici.KullaniciAdi, SifreAraci.Hashle(istek.Sifre));

                audit.Yaz("Guncelleme", "Kullanici", kullanici.KullaniciAdi,
                    "Şifre özeti PBKDF2'ye yükseltildi.");
            }

            HttpContext.Session.SetInt32("KullaniciId", kullanici.KullaniciId);
            HttpContext.Session.SetString("KullaniciAdi", kullanici.KullaniciAdi);
            HttpContext.Session.SetString("AdSoyad", kullanici.AdSoyad);
            HttpContext.Session.SetString("Rol", kullanici.Rol.ToString());
            audit.Yaz("Giris", "Kullanici", kullanici.KullaniciAdi, kullanici.Rol + " rolüyle giriş yapıldı.");
            return Ok(new
            {
                kullaniciAdi = kullanici.KullaniciAdi,
                adSoyad = kullanici.AdSoyad,
                rol = kullanici.Rol.ToString()
            });
        }

        /// <summary>
        /// Arayüz her sayfa açılışında burayı çağırıp giriş durumunu öğrenir.
        ///
        /// Bilgi oturumdan değil VERİTABANINDAN okunur. Oturumdan okunsaydı
        /// pasife alınmış bir kullanıcı, oturumu sürdüğü sürece arayüzde
        /// giriş yapmış görünmeye devam ederdi; ekranlar açılır, istekler ise
        /// tek tek reddedilirdi. Kullanıcı bunu "sistem bozuldu" diye
        /// anlardı, "hesabım kapatıldı" diye değil.
        /// </summary>
        [HttpGet("oturum")]
        public IActionResult OturumBilgisi()
        {
            string? kullaniciAdi = HttpContext.Session.GetString("KullaniciAdi");

            if (string.IsNullOrWhiteSpace(kullaniciAdi))
            {
                return Unauthorized("Oturum bulunamadı.");
            }

            Kullanici kullanici = kullaniciDeposu.AdlaBul(kullaniciAdi);

            if (kullanici == null || !kullanici.Aktiflik)
            {
                HttpContext.Session.Clear();
                return Unauthorized("Hesabınız artık etkin değil. Lütfen yeniden giriş yapın.");
            }

            // Rol veya ad soyad değişmiş olabilir; oturumdaki kopya tazelenir.
            HttpContext.Session.SetString("Rol", kullanici.Rol.ToString());
            HttpContext.Session.SetString("AdSoyad", kullanici.AdSoyad);

            return Ok(new
            {
                kullaniciAdi = kullanici.KullaniciAdi,
                adSoyad = kullanici.AdSoyad,
                rol = kullanici.Rol.ToString()
            });
        }

        [HttpPost("cikis")]
        public IActionResult CikisYap()
        {
            audit.Yaz("Cikis", "Kullanici", HttpContext.Session.GetString("KullaniciAdi"), "Oturum kapatıldı.");
            HttpContext.Session.Clear();
            return Ok("Çıkış yapıldı.");
        }
        /// <summary>
        /// Ilk kurulumda dort rol icin baslangic kullanicilarini olusturur.
        /// Sabit sifreler kullandigi ve oturum aramadigi icin yalnizca
        /// Development ortaminda calisir; uretimde uc hic yokmus gibi 404 doner.
        /// </summary>
        [HttpPost("kurulum")]
        public IActionResult BaslangicKullanicilari()
        {
            if (!ortam.IsDevelopment())
            {
                return NotFound();
            }

            if (kullaniciDeposu.AdlaBul("admin") != null)
            {
                return BadRequest("Kullanıcılar zaten oluşturulmuş.");
            }

            var liste = new List<Kullanici>
    {
        new Kullanici { KullaniciAdi = "admin",    SifreHash = SifreAraci.Hashle("admin123"),    AdSoyad = "İşletme Sahibi", Rol = Rol.Admin,    Aktiflik = true },
        new Kullanici { KullaniciAdi = "kasiyer",  SifreHash = SifreAraci.Hashle("kasiyer123"),  AdSoyad = "Kasiyer",        Rol = Rol.Kasiyer,  Aktiflik = true },
        new Kullanici { KullaniciAdi = "muhasebe", SifreHash = SifreAraci.Hashle("muhasebe123"), AdSoyad = "Muhasebe",       Rol = Rol.Muhasebe, Aktiflik = true },
        new Kullanici { KullaniciAdi = "ik",       SifreHash = SifreAraci.Hashle("ik123"),       AdSoyad = "İnsan Kaynakları", Rol = Rol.IK,     Aktiflik = true }
    };

            foreach (var kullanici in liste)
            {
                kullaniciDeposu.Ekle(kullanici);
            }

            return Ok("4 kullanıcı oluşturuldu.");
        }

        [HttpPost("kullanici-ekle")]
        [YetkiKontrol("Admin")]
        public IActionResult KullaniciEkle(KullaniciEkleIstek istek)
        {
            if (string.IsNullOrWhiteSpace(istek.KullaniciAdi) || string.IsNullOrWhiteSpace(istek.Sifre))
            {
                return BadRequest("Kullanıcı adı ve şifre boş olamaz.");
            }

            if (istek.Sifre.Length < 6)
            {
                return BadRequest("Şifre en az 6 karakter olmalıdır.");
            }

            if (kullaniciDeposu.AdlaBul(istek.KullaniciAdi) != null)
            {
                return BadRequest("Bu kullanıcı adı zaten mevcut.");
            }

            var kullanici = new Kullanici
            {
                KullaniciAdi = istek.KullaniciAdi,
                SifreHash = SifreAraci.Hashle(istek.Sifre),
                AdSoyad = istek.AdSoyad,
                Rol = istek.Rol,
                Aktiflik = true
            };

            kullaniciDeposu.Ekle(kullanici);
            audit.Yaz("Ekleme", "Kullanici", istek.KullaniciAdi, istek.Rol + " rolüyle kullanıcı oluşturuldu.");

            return Ok("Kullanıcı oluşturuldu.");
        }
        [HttpGet("kullanicilar")]
        [YetkiKontrol("Admin")]
        public IActionResult Kullanicilar()
        {
            var liste = kullaniciDeposu.TumunuGetir().Select(k => new
            {
                kullaniciAdi = k.KullaniciAdi,
                adSoyad = k.AdSoyad,
                rol = k.Rol.ToString(),
                aktiflik = k.Aktiflik
            }).ToList();

            return Ok(liste);
        }

        [HttpPut("kullanici-durum/{kullaniciAdi}")]
        [YetkiKontrol("Admin")]
        public IActionResult KullaniciDurumDegistir(string kullaniciAdi, DurumIstek istek)
        {
            var kullanici = kullaniciDeposu.AdlaBul(kullaniciAdi);

            if (kullanici == null)
            {
                return NotFound("Kullanıcı bulunamadı.");
            }

            if (kullaniciAdi == HttpContext.Session.GetString("KullaniciAdi"))
            {
                return BadRequest("Kendi hesabınızı pasife alamazsınız.");
            }

            kullaniciDeposu.DurumDegistir(kullaniciAdi, istek.Aktiflik);
            audit.Yaz("Guncelleme", "Kullanici", kullaniciAdi,
                "Durum: " + (kullanici.Aktiflik ? "Aktif" : "Pasif") + " → " + (istek.Aktiflik ? "Aktif" : "Pasif"));

            return Ok("Kullanıcı durumu güncellendi.");
        }
    }
}
