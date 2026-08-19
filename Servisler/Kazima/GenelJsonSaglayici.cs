using System;
using System.Collections.Generic;
using System.Text.Json;
using RestoranAPI.Models;

namespace RestoranAPI.Servisler.Kazima
{
    public class GenelJsonEslemesi
    {
        public string? CevapAnahtari { get; set; }
        public string? DiziYolu { get; set; }
        public string AdAlani { get; set; } = "name";
        public string? AciklamaAlani { get; set; } = "description";
        public string FiyatAlani { get; set; } = "price";
        public string? KategoriAlani { get; set; } = "category";
    }

    public class GenelJsonSaglayici : IMenuSaglayici
    {
        private GenelJsonEslemesi esleme;

        public GenelJsonSaglayici(GenelJsonEslemesi gelenEsleme)
        {
            esleme = gelenEsleme ?? new GenelJsonEslemesi();
        }

        public string Ad
        {
            get { return "GenelJson"; }
        }

        public bool AdresiTaniyorMu(string adres)
        {
            return false;
        }

        public bool CevabiTaniyorMu(YakalananCevap cevap)
        {
            if (cevap == null || string.IsNullOrWhiteSpace(cevap.Govde))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(esleme.CevapAnahtari))
            {
                return false;
            }

            return cevap.Url.Contains(esleme.CevapAnahtari, StringComparison.OrdinalIgnoreCase);
        }

        public List<CekilenUrun> Ayikla(YakalananCevap cevap, KazimaBaglami baglam)
        {
            var urunler = new List<CekilenUrun>();

            using var belge = JsonDocument.Parse(cevap.Govde);
            var dizi = DiziyiBul(belge.RootElement);

            if (dizi == null)
            {
                baglam.Rapor.Add("GenelJson: ürün dizisi bulunamadı.");
                return urunler;
            }

            foreach (var oge in dizi.Value.EnumerateArray())
            {
                string ad = MetinAl(oge, esleme.AdAlani, baglam.Dil);

                if (string.IsNullOrWhiteSpace(ad))
                {
                    continue;
                }

                urunler.Add(new CekilenUrun
                {
                    Ad = ad,
                    Aciklama = MetinAl(oge, esleme.AciklamaAlani, baglam.Dil),
                    Kategori = MetinAl(oge, esleme.KategoriAlani, baglam.Dil),
                    Fiyat = SayiAl(oge, esleme.FiyatAlani),
                    ParaBirimi = baglam.ParaBirimi
                });
            }

            baglam.Rapor.Add("GenelJson: " + urunler.Count + " satır ayıklandı.");

            return urunler;
        }

        private JsonElement? DiziyiBul(JsonElement kok)
        {
            if (kok.ValueKind == JsonValueKind.Array)
            {
                return kok;
            }

            if (!string.IsNullOrWhiteSpace(esleme.DiziYolu))
            {
                var mevcut = kok;

                foreach (var parca in esleme.DiziYolu.Split('.', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (mevcut.ValueKind != JsonValueKind.Object)
                    {
                        return null;
                    }

                    if (!mevcut.TryGetProperty(parca, out var alt))
                    {
                        return null;
                    }

                    mevcut = alt;
                }

                if (mevcut.ValueKind == JsonValueKind.Array)
                {
                    return mevcut;
                }

                return null;
            }

            if (kok.ValueKind == JsonValueKind.Object)
            {
                foreach (var alan in kok.EnumerateObject())
                {
                    if (alan.Value.ValueKind == JsonValueKind.Array)
                    {
                        return alan.Value;
                    }
                }
            }

            return null;
        }

        private string MetinAl(JsonElement oge, string alan, string dil)
        {
            if (string.IsNullOrWhiteSpace(alan) || oge.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!oge.TryGetProperty(alan, out var deger))
            {
                return null;
            }

            if (deger.ValueKind == JsonValueKind.String)
            {
                return deger.GetString()?.Trim();
            }

            if (deger.ValueKind == JsonValueKind.Object)
            {
                if (deger.TryGetProperty(dil, out var dilli) && dilli.ValueKind == JsonValueKind.String)
                {
                    return dilli.GetString()?.Trim();
                }

                foreach (var alt in deger.EnumerateObject())
                {
                    if (alt.Value.ValueKind == JsonValueKind.String)
                    {
                        return alt.Value.GetString()?.Trim();
                    }
                }
            }

            return null;
        }

        private decimal? SayiAl(JsonElement oge, string alan)
        {
            if (string.IsNullOrWhiteSpace(alan) || oge.ValueKind != JsonValueKind.Object)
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

            if (deger.ValueKind == JsonValueKind.String
                && decimal.TryParse(deger.GetString(), System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out decimal sonuc))
            {
                return sonuc;
            }

            return null;
        }
    }
}