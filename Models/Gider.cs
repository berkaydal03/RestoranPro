using System;

namespace RestoranAPI.Models
{
    public enum GiderKategorisi
    {
        Personel, Kira, Elektrik, Su, DogalGaz, Internet, Malzeme, Bakim, Vergi, Diger
    }

    public class Gider
    {
        public int GiderId { get; set; }
        public DateTime Tarih { get; set; }
        public GiderKategorisi Kategori { get; set; }
        public decimal Tutar { get; set; }
        public string? Aciklama { get; set; }
        public bool TekrarEden { get; set; }
        public string? KaydedenKullanici { get; set; }
        public DateTime KayitZamani { get; set; }
    }

    public class GiderEkleIstek
    {
        public DateTime Tarih { get; set; }
        public GiderKategorisi Kategori { get; set; }
        public decimal Tutar { get; set; }
        public string? Aciklama { get; set; }
        public bool TekrarEden { get; set; }
    }
}