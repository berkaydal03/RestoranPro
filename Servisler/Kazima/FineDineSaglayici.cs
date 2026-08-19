using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using RestoranAPI.Models;

namespace RestoranAPI.Servisler.Kazima
{
    public class FineDineSaglayici : IMenuSaglayici
    {
        public string Ad
        {
            get { return "FineDine"; }
        }

        public bool AdresiTaniyorMu(string adres)
        {
            if (string.IsNullOrWhiteSpace(adres))
            {
                return false;
            }

            return adres.Contains("finedinemenu.com", StringComparison.OrdinalIgnoreCase);
        }

        public bool CevabiTaniyorMu(YakalananCevap cevap)
        {
            if (cevap == null || string.IsNullOrWhiteSpace(cevap.Url))
            {
                return false;
            }

            if (!cevap.Url.Contains("flat-list", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return !string.IsNullOrWhiteSpace(cevap.Govde) && cevap.Govde.TrimStart().StartsWith("[");
        }

        public List<CekilenUrun> Ayikla(YakalananCevap cevap, KazimaBaglami baglam)
        {
            var urunler = new List<CekilenUrun>();

            using var belge = JsonDocument.Parse(cevap.Govde);
            var kok = belge.RootElement;

            if (kok.ValueKind != JsonValueKind.Array)
            {
                baglam.Rapor.Add("FineDine: beklenen dizi yapısı bulunamadı.");
                return urunler;
            }

            var kategoriler = new Dictionary<string, string>();

            foreach (var oge in kok.EnumerateArray())
            {
                if (MetinAl(oge, "type") != "section")
                {
                    continue;
                }

                string id = MetinAl(oge, "_id");
                string ad = CokDilliAl(oge, "name", baglam.Dil);

                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(ad))
                {
                    kategoriler[id] = ad;
                }
            }

            baglam.Rapor.Add("FineDine: " + kategoriler.Count + " kategori bulundu.");

            int urunSayisi = 0;
            int fiyatsiz = 0;
            int tukenen = 0;

            foreach (var oge in kok.EnumerateArray())
            {
                if (MetinAl(oge, "type") == "section")
                {
                    continue;
                }

                if (oge.TryGetProperty("published", out var yayinOge)
                    && yayinOge.ValueKind == JsonValueKind.False)
                {
                    continue;
                }

                string ad = CokDilliAl(oge, "name", baglam.Dil);

                if (string.IsNullOrWhiteSpace(ad))
                {
                    continue;
                }

                urunSayisi = urunSayisi + 1;

                bool tukendi = oge.TryGetProperty("soldout", out var tukenOge)
                               && tukenOge.ValueKind == JsonValueKind.True;

                if (tukendi)
                {
                    tukenen = tukenen + 1;
                }

                string kategori = KategoriBul(oge, kategoriler);
                string aciklama = CokDilliAl(oge, "description", baglam.Dil);

                var porsiyonlar = PorsiyonlariBul(oge, baglam.Dil, baglam.ParaBirimi);

                if (porsiyonlar.Count == 0)
                {
                    fiyatsiz = fiyatsiz + 1;

                    urunler.Add(new CekilenUrun
                    {
                        Kategori = kategori,
                        Ad = ad,
                        Aciklama = aciklama,
                        Fiyat = null,
                        ParaBirimi = baglam.ParaBirimi,
                        TukendiMi = tukendi
                    });

                    continue;
                }

                if (!baglam.PorsiyonlariAyir)
                {
                    var enUcuz = porsiyonlar.OrderBy(p => p.Fiyat).First();

                    urunler.Add(new CekilenUrun
                    {
                        Kategori = kategori,
                        Ad = ad,
                        Aciklama = aciklama,
                        Fiyat = enUcuz.Fiyat,
                        PorsiyonAdi = enUcuz.Tanim,
                        ParaBirimi = baglam.ParaBirimi,
                        TukendiMi = tukendi
                    });

                    continue;
                }

                foreach (var porsiyon in porsiyonlar)
                {
                    string tamAd = ad;

                    if (porsiyonlar.Count > 1 && !string.IsNullOrWhiteSpace(porsiyon.Tanim))
                    {
                        tamAd = ad + " — " + porsiyon.Tanim;
                    }

                    urunler.Add(new CekilenUrun
                    {
                        Kategori = kategori,
                        Ad = tamAd,
                        Aciklama = aciklama,
                        Fiyat = porsiyon.Fiyat,
                        PorsiyonAdi = porsiyon.Tanim,
                        ParaBirimi = baglam.ParaBirimi,
                        TukendiMi = tukendi
                    });
                }
            }

            baglam.Rapor.Add("FineDine: kaynakta " + urunSayisi + " ürün, çıktıda " + urunler.Count + " satır.");
            baglam.Rapor.Add("FineDine: fiyatsız " + fiyatsiz + ", tükenmiş " + tukenen + ".");

            return urunler;
        }

        private string KategoriBul(JsonElement oge, Dictionary<string, string> kategoriler)
        {
            string parentId = MetinAl(oge, "parentId");

            if (!string.IsNullOrWhiteSpace(parentId) && kategoriler.ContainsKey(parentId))
            {
                return kategoriler[parentId];
            }

            string yol = MetinAl(oge, "path");

            if (string.IsNullOrWhiteSpace(yol))
            {
                return null;
            }

            var parcalar = yol.Split(',', StringSplitOptions.RemoveEmptyEntries);

            for (int i = parcalar.Length - 1; i >= 0; i--)
            {
                if (kategoriler.ContainsKey(parcalar[i]))
                {
                    return kategoriler[parcalar[i]];
                }
            }

            return null;
        }

        private List<(decimal Fiyat, string Tanim)> PorsiyonlariBul(JsonElement oge, string dil, string paraBirimi)
        {
            var liste = new List<(decimal, string)>();

            if (!oge.TryGetProperty("prices", out var fiyatlar))
            {
                return liste;
            }

            if (fiyatlar.ValueKind != JsonValueKind.Array)
            {
                return liste;
            }

            foreach (var fiyatOge in fiyatlar.EnumerateArray())
            {
                decimal? deger = ParaBirimliDegerBul(fiyatOge, paraBirimi);

                if (!deger.HasValue)
                {
                    deger = SayiAl(fiyatOge, "value");
                }

                if (!deger.HasValue || deger.Value <= 0)
                {
                    continue;
                }

                liste.Add((deger.Value, CokDilliAl(fiyatOge, "definition", dil)));
            }

            return liste;
        }

        private decimal? ParaBirimliDegerBul(JsonElement fiyatOge, string paraBirimi)
        {
            if (!fiyatOge.TryGetProperty("currencies", out var birimler))
            {
                return null;
            }

            if (birimler.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            foreach (var birim in birimler.EnumerateArray())
            {
                string kod = MetinAl(birim, "code");

                if (!string.Equals(kod, paraBirimi, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                decimal? deger = SayiAl(birim, "value");

                if (deger.HasValue && deger.Value > 0)
                {
                    return deger;
                }
            }

            return null;
        }

        private decimal? SayiAl(JsonElement oge, string alan)
        {
            if (oge.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!oge.TryGetProperty(alan, out var deger))
            {
                return null;
            }

            if (deger.ValueKind == JsonValueKind.Number)
            {
                return deger.GetDecimal();
            }

            if (deger.ValueKind == JsonValueKind.String)
            {
                if (decimal.TryParse(deger.GetString(), System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out decimal sonuc))
                {
                    return sonuc;
                }
            }

            return null;
        }

        private string MetinAl(JsonElement oge, string alan)
        {
            if (oge.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!oge.TryGetProperty(alan, out var deger))
            {
                return null;
            }

            if (deger.ValueKind == JsonValueKind.String)
            {
                return deger.GetString();
            }

            return null;
        }

        private string CokDilliAl(JsonElement oge, string alan, string dil)
        {
            if (oge.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!oge.TryGetProperty(alan, out var deger))
            {
                return null;
            }

            if (deger.ValueKind == JsonValueKind.String)
            {
                return deger.GetString();
            }

            if (deger.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (deger.TryGetProperty(dil, out var secilen)
                && secilen.ValueKind == JsonValueKind.String)
            {
                string metin = secilen.GetString();

                if (!string.IsNullOrWhiteSpace(metin))
                {
                    return metin.Trim();
                }
            }

            string[] yedekDiller = { "tr", "en" };

            foreach (var yedek in yedekDiller)
            {
                if (deger.TryGetProperty(yedek, out var yedekDeger)
                    && yedekDeger.ValueKind == JsonValueKind.String)
                {
                    string metin = yedekDeger.GetString();

                    if (!string.IsNullOrWhiteSpace(metin))
                    {
                        return metin.Trim();
                    }
                }
            }

            return null;
        }
    }
}