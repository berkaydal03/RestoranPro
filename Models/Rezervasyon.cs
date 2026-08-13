using System;

namespace RestoranAPI.Models
{
    public enum Durum
    {
        Beklemede, Onaylandi, MusteriGeldi, Tamamlandi, IptalEdildi, MusteriGelmedi
    }

    public class Rezervasyon
    {
        public string RezNo { get; set; }
        public string AdSoyad { get; set; }
        public string TelNo { get; set; }
        public int KisiSayisi { get; set; }
        public DateTime RezZaman { get; set; }
        public string RezSure { get; set; }
        public string AtananMasaNo { get; set; }
        public Durum RezDurum { get; set; }
        public string OzelNot { get; set; }
    }
}