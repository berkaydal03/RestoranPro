using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Playwright;
using RestoranAPI.Models;

namespace RestoranAPI.Servisler
{
    public class MenuKesifServisi
    {
        private IceAktarimAyarlari ayarlar;

        public MenuKesifServisi(IConfiguration config)
        {
            ayarlar = new IceAktarimAyarlari();
            config.GetSection("MenuIceAktarim").Bind(ayarlar);
        }

        public IceAktarimAyarlari AyarlariGetir()
        {
            return ayarlar;
        }

        public async Task<KesifSonucu> KesifYap(string hedefAdres)
        {
            var sonuc = new KesifSonucu();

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
                sonuc.Mesaj = "Hedef adres tanımlı değil. appsettings dosyasından veya istek ile belirtiniz.";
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

            var yakalananlar = new List<object>();

            using var playwright = await Playwright.CreateAsync();

            await using var tarayici = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = !ayarlar.TarayiciGorunur,
                SlowMo = ayarlar.TarayiciGorunur ? 400 : 0
            });

            var baglam = await tarayici.NewContextAsync(new BrowserNewContextOptions
            {
                ViewportSize = new ViewportSize { Width = 1400, Height = 900 },
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36"
            });

            var sayfa = await baglam.NewPageAsync();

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

                    if (govde.Length < 200)
                    {
                        return;
                    }

                    yakalananlar.Add(new
                    {
                        url = cevap.Url,
                        durum = cevap.Status,
                        uzunluk = govde.Length,
                        onIzleme = govde.Length > 800 ? govde.Substring(0, 800) : govde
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

                    sonuc.Rapor.Add(adim + ". Gezinme: " + araAdres);

                    await sayfa.GotoAsync(araAdres, new PageGotoOptions
                    {
                        WaitUntil = WaitUntilState.NetworkIdle,
                        Timeout = 60000
                    });

                    await sayfa.ScreenshotAsync(new PageScreenshotOptions
                    {
                        Path = Path.Combine(klasor, adim + "-gezinme.png"),
                        FullPage = true
                    });

                    adim = adim + 1;
                }
            }

            sonuc.Rapor.Add(adim + ". Hedef sayfa açılıyor.");

            await sayfa.GotoAsync(adres, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 90000
            });

            await sayfa.WaitForTimeoutAsync(ayarlar.BeklemeSuresiMs);

            await sayfa.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(klasor, "hedef-sayfa.png"),
                FullPage = true
            });

            string html = await sayfa.ContentAsync();
            File.WriteAllText(Path.Combine(klasor, "hedef-sayfa.html"), html);
            sonuc.Rapor.Add("HTML kaydedildi: " + html.Length + " karakter");

            string metin = await sayfa.EvaluateAsync<string>("() => document.body.innerText");
            File.WriteAllText(Path.Combine(klasor, "sayfa-metni.txt"), metin);
            sonuc.Rapor.Add("Sayfa metni kaydedildi: " + metin.Length + " karakter");

            var siniflar = await sayfa.EvaluateAsync<string[]>(@"() => {
                const sayac = {};
                document.querySelectorAll('*').forEach(e => {
                    if (e.className && typeof e.className === 'string') {
                        e.className.split(' ').forEach(c => {
                            if (c.trim()) {
                                sayac[c] = (sayac[c] || 0) + 1;
                            }
                        });
                    }
                });
                return Object.entries(sayac)
                    .filter(([k, v]) => v > 2)
                    .sort((a, b) => b[1] - a[1])
                    .slice(0, 80)
                    .map(([k, v]) => v + ' adet  ->  ' + k);
            }");

            File.WriteAllLines(Path.Combine(klasor, "css-siniflari.txt"), siniflar);
            sonuc.Rapor.Add("CSS sınıf dökümü kaydedildi.");

            var ayarlarJson = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(
                Path.Combine(klasor, "yakalanan-istekler.json"),
                JsonSerializer.Serialize(yakalananlar, ayarlarJson));

            sonuc.Rapor.Add(yakalananlar.Count + " adet JSON isteği yakalandı.");

            await tarayici.CloseAsync();

            sonuc.Basarili = true;
            sonuc.YakalananJsonSayisi = yakalananlar.Count;
            sonuc.CiktiKlasoru = klasor;
            sonuc.Mesaj = "Keşif tamamlandı.";

            File.WriteAllLines(Path.Combine(klasor, "rapor.txt"), sonuc.Rapor);

            return sonuc;
        }
    }
}