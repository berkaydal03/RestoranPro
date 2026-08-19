using System;

namespace RestoranAPI.Models
{
    public class RezervasyonIstek
    {
        public string AdSoyad { get; set; }
        public string TelNo { get; set; }
        public int KisiSayisi { get; set; }
        public DateTime RezZaman { get; set; }
        public string OzelNot { get; set; }
        public string SecilenMasaNo { get; set; }
        public RezervasyonKaynagi Kaynak { get; set; }
    }
}