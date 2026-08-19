using System;

namespace RestoranAPI.Models
{
    public class PuantajKaydi
    {
        public int PuantajId { get; set; }
        public string PersonelNo { get; set; }
        public string? AdSoyad { get; set; }
        public string? Gorev { get; set; }
        public DateTime Tarih { get; set; }
        public DateTime? GirisZamani { get; set; }
        public DateTime? CikisZamani { get; set; }
        public string? PlanlananVardiya { get; set; }
        public string? Aciklama { get; set; }
        public string? KaydedenKullanici { get; set; }

        public decimal CalisilanSaat { get; set; }
        public decimal PlanlananSaat { get; set; }
        public decimal FarkSaat { get; set; }
        public string Durum { get; set; }
        public int GecKalmaDakika { get; set; }
    }

    public class GirisIstekPuantaj
    {
        public string PersonelNo { get; set; }
        public DateTime? Tarih { get; set; }
        public string? Aciklama { get; set; }
    }

    public class ElleKayitIstek
    {
        public string PersonelNo { get; set; }
        public DateTime Tarih { get; set; }
        public string? GirisSaati { get; set; }
        public string? CikisSaati { get; set; }
        public string? Aciklama { get; set; }
    }
}