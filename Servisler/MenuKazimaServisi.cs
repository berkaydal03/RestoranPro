using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Playwright;
using RestoranAPI.Models;
using RestoranAPI.Servisler.Kazima;

namespace RestoranAPI.Servisler
{
    public class MenuKazimaServisi
    {
        private IceAktarimAyarlari ayarlar;
        private List<IMenuSaglayici> saglayicilar;

        public MenuKazimaServisi(IConfiguration config)
        {
            ayarlar = new IceAktarimAyarlari();
            config.GetSection("MenuIceAktarim").Bind(ayarlar);

            var genelEsleme = new GenelJsonEslemesi();
            config.GetSection("MenuIceAktarim:GenelEsleme").Bind(genelEsleme);

            saglayicilar = new List<IMenuSaglayici>
            {
                new FineDineSaglayici(),
                new GenelJsonSaglayici(genelEsleme)
            };
        }

        public IceAktarimAyarlari AyarlariGetir()
        {
            return ayarlar;
        }

        public List<string> SaglayiciAdlari()
        {
            return saglayicilar.Select(s => s.Ad).ToList();
        }

        public async Task<KazimaSonucu> Kazi(string hedefAdres, KazimaBaglami baglam)
        {
            var sonuc = new KazimaSonucu();

            if (!ayarlar.Etkin)
            {
                sonuc.Basarili = false;
                sonuc.Mesaj = "İçe aktarım modülü yapılandırmada kapalı.";
                return sonuc;
            }

            string adres = string.IsNullOrWhiteSpace(hedefAdres) ? ayarlar.HedefAdres : hedefAdres;

            if (string.IsNullOrWhiteSpace(adres))
            {
                sonuc.Basarili = false;
                sonuc.Mesaj = "Hedef adres tanımlı değil.";
                return sonuc;
            }

            // Tarayıcı sunucunun içinde çalışır; adres denetlenmeden açılırsa
            // bu uç, sunucunun iç ağına istek attırma aracına dönüşür.
            if (!RestoranAPI.Altyapi.DisAdresDogrulayici.TumuGecerli(
                    adres, ayarlar.GezinmeAdimlari, out string adresHatasi))
            {
                sonuc.Basarili = false;
                sonuc.Mesaj = adresHatasi;
                return sonuc;
            }

            string klasorAdi = string.IsNullOrWhiteSpace(ayarlar.CiktiKlasoru) ? "iceaktarim" : ayarlar.CiktiKlasoru;
            string klasor = Path.Combine(Directory.GetCurrentDirectory(), klasorAdi);
            Directory.CreateDirectory(klasor);

            var yakalananlar = new List<YakalananCevap>();

            using var playwright = await Playwright.CreateAsync();

            await using var tarayici = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = !ayarlar.TarayiciGorunur,
                SlowMo = ayarlar.TarayiciGorunur ? 300 : 0

            });

            var tarayiciBaglami = await tarayici.NewContextAsync(new BrowserNewContextOptions
            {
                ViewportSize = new ViewportSize { Width = 1400, Height = 900 },
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36"
            });

            var sayfa = await tarayiciBaglami.NewPageAsync();

            sayfa.Response += async (_, cevap) =>
            {
                try
                {
                    string tur = cevap.Headers.ContainsKey("content-type") ? cevap.Headers["content-type"] : "";

                    if (!tur.Contains("json"))
                    {
                        return;
                    }

                    string govde = await cevap.TextAsync();

                    if (govde.Length < 100)
                    {
                        return;
                    }

                    yakalananlar.Add(new YakalananCevap
                    {
                        Url = cevap.Url,
                        IcerikTuru = tur,
                        Govde = govde
                    });
                }
                catch
                {
                }
            };

            int adim = 1;

            if (ayarlar.GezinmeAdimlari != null)
            {
                foreach (var araAdres in ayarlar.GezinmeAdimlari)
                {
                    if (string.IsNullOrWhiteSpace(araAdres))
                    {
                        continue;
                    }

                    baglam.Rapor.Add(adim + ". Gezinme: " + araAdres);

                    await sayfa.GotoAsync(araAdres, new PageGotoOptions
                    {
                        WaitUntil = WaitUntilState.DOMContentLoaded,
                        Timeout = 60000
                    });

                    await sayfa.WaitForTimeoutAsync(1500);
                    adim = adim + 1;
                }
            }

            baglam.Rapor.Add(adim + ". Menü sayfası açılıyor.");

            await sayfa.GotoAsync(adres, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 90000
            });
                
            await sayfa.WaitForTimeoutAsync(ayarlar.BeklemeSuresiMs);

            await sayfa.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(klasor, "menu-goruntu.png"),
                FullPage = true
            });

            await tarayici.CloseAsync();

            baglam.Rapor.Add("Yakalanan JSON cevabı: " + yakalananlar.Count);

            var secilen = SaglayiciSec(adres, yakalananlar, baglam);

            if (secilen.Saglayici == null)
            {
                sonuc.Basarili = false;
                sonuc.Mesaj = "Bu kaynak için uygun sağlayıcı bulunamadı. " +
                              "Yeni bir sağlayıcı ekleyin veya GenelEsleme ayarını yapılandırın.";
                sonuc.Rapor = baglam.Rapor;

                var urlListesi = yakalananlar.Select(y => y.Url + "  (" + y.Govde.Length + " karakter)").ToList();
                File.WriteAllLines(Path.Combine(klasor, "yakalanan-url-listesi.txt"), urlListesi);
                sonuc.Rapor.Add("Yakalanan adresler dosyaya yazıldı: yakalanan-url-listesi.txt");

                return sonuc;
            }

            baglam.Rapor.Add("Seçilen sağlayıcı: " + secilen.Saglayici.Ad);
            baglam.Rapor.Add("Kaynak uç: " + secilen.Cevap.Url);

            File.WriteAllText(Path.Combine(klasor, "ham-veri.json"), secilen.Cevap.Govde);

            var urunler = secilen.Saglayici.Ayikla(secilen.Cevap, baglam);

            var jsonAyar = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            File.WriteAllText(
                Path.Combine(klasor, "ayiklanan-urunler.json"),
                JsonSerializer.Serialize(urunler, jsonAyar));

            sonuc.Basarili = true;
            sonuc.Mesaj = "Kazıma tamamlandı.";
            sonuc.Urunler = urunler;
            sonuc.CiktiKlasoru = klasor;
            sonuc.SaglayiciAdi = secilen.Saglayici.Ad;
            sonuc.Rapor = baglam.Rapor;

            File.WriteAllLines(Path.Combine(klasor, "kazima-raporu.txt"), sonuc.Rapor);

            return sonuc;
        }

        private (IMenuSaglayici Saglayici, YakalananCevap Cevap) SaglayiciSec(
            string adres, List<YakalananCevap> yakalananlar, KazimaBaglami baglam)
        {
            var adresiTaniyanlar = saglayicilar.Where(s => s.AdresiTaniyorMu(adres)).ToList();

            foreach (var saglayici in adresiTaniyanlar)
            {
                var cevap = yakalananlar
                    .OrderByDescending(y => y.Govde.Length)
                    .FirstOrDefault(y => saglayici.CevabiTaniyorMu(y));

                if (cevap != null)
                {
                    return (saglayici, cevap);
                }
            }

            foreach (var saglayici in saglayicilar.Except(adresiTaniyanlar))
            {
                var cevap = yakalananlar
                    .OrderByDescending(y => y.Govde.Length)
                    .FirstOrDefault(y => saglayici.CevabiTaniyorMu(y));

                if (cevap != null)
                {
                    baglam.Rapor.Add("Adres tanınmadı, cevap içeriğinden eşleşme bulundu.");
                    return (saglayici, cevap);
                }
            }

            return (null, null);
        }
    }
}