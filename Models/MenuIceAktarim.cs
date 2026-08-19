using System;
using System.Collections.Generic;

namespace RestoranAPI.Models
{
    public class IceAktarimAyarlari
    {
        public bool Etkin { get; set; }
        public string? HedefAdres { get; set; }
        public List<string>? GezinmeAdimlari { get; set; }
        public bool TarayiciGorunur { get; set; }
        public int BeklemeSuresiMs { get; set; }
        public string? CiktiKlasoru { get; set; }
        public GenelEslemeAyari? GenelEsleme { get; set; }
    }

    public class CekilenUrun
    {
        public string? Kategori { get; set; }
        public string Ad { get; set; }
        public string? Aciklama { get; set; }
        public decimal? Fiyat { get; set; }
        public string? PorsiyonAdi { get; set; }
        public string? ParaBirimi { get; set; }
        public bool TukendiMi { get; set; }
    }

    public class KesifSonucu
    {
        public bool Basarili { get; set; }
        public string? Mesaj { get; set; }
        public int YakalananJsonSayisi { get; set; }
        public List<string> Rapor { get; set; } = new List<string>();
        public string? CiktiKlasoru { get; set; }
    }

    public class KazimaSonucu
    {
        public bool Basarili { get; set; }
        public string? Mesaj { get; set; }
        public List<string> Rapor { get; set; } = new List<string>();
        public List<CekilenUrun> Urunler { get; set; } = new List<CekilenUrun>();
        public string? CiktiKlasoru { get; set; }
        public string? SaglayiciAdi { get; set; }
    }

    public class IceAktarimIstek
    {
        public List<CekilenUrun> Urunler { get; set; } = new List<CekilenUrun>();
        public string KodOneki { get; set; } = "M";
        public bool MevcutlariAtla { get; set; } = true;
    }

    public class IceAktarimSonucu
    {
        public int Eklenen { get; set; }
        public int Atlanan { get; set; }
        public int Hatali { get; set; }
        public List<string> Detaylar { get; set; } = new List<string>();
    }
}
public class GenelEslemeAyari
{
    public string? CevapAnahtari { get; set; }
    public string? DiziYolu { get; set; }
    public string? AdAlani { get; set; }
    public string? AciklamaAlani { get; set; }
    public string? FiyatAlani { get; set; }
    public string? KategoriAlani { get; set; }
}