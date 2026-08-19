using System;
using System.Collections.Generic;

namespace RestoranAPI.Models
{
    public enum AdisyonDurumu
    {
        Acik, Kapandi, Iptal
    }

    public enum OdemeTipi
    {
        Nakit, KrediKarti, YemekKarti, Diger
    }

    public class Adisyon
    {
        public int AdisyonId { get; set; }
        public string AdisyonNo { get; set; }
        public int MasaId { get; set; }
        public string? MasaNo { get; set; }
        public int? RezervasyonId { get; set; }
        public string? RezNo { get; set; }
        public string? MusteriAdi { get; set; }
        public int KisiSayisi { get; set; }
        public DateTime AcilisZamani { get; set; }
        public DateTime? KapanisZamani { get; set; }
        public AdisyonDurumu Durum { get; set; }
        public decimal ToplamTutar { get; set; }
        public decimal OdenenTutar { get; set; }
        public decimal KalanTutar { get; set; }
        public string? AcanKullanici { get; set; }
        public string? Aciklama { get; set; }
        public int KalemSayisi { get; set; }
        public int GecenDakika { get; set; }
        public List<string>? BagliMasalar { get; set; }
        public int ToplamKapasite { get; set; }
    }

    public class AdisyonKalemi
    {
        public int KalemId { get; set; }
        public int AdisyonId { get; set; }
        public int MenuUrunId { get; set; }
        public string? MenuKodu { get; set; }
        public string? UrunAdi { get; set; }
        public int Adet { get; set; }
        public decimal BirimFiyat { get; set; }
        public decimal ToplamFiyat { get; set; }
        public DateTime EklenmeZamani { get; set; }
        public string? EkleyenKullanici { get; set; }
        public bool IptalEdildi { get; set; }
        public string? Aciklama { get; set; }
    }

    public class Odeme
    {
        public int OdemeId { get; set; }
        public int AdisyonId { get; set; }
        public decimal Tutar { get; set; }
        public OdemeTipi OdemeTipi { get; set; }
        public DateTime Zaman { get; set; }
        public string? AlanKullanici { get; set; }
    }

    public class AdisyonAcIstek
    {
        public string MasaNo { get; set; }
        public string? RezNo { get; set; }
        public int KisiSayisi { get; set; }
        public string? Aciklama { get; set; }
    }

    public class KalemEkleIstek
    {
        public string MenuKodu { get; set; }
        public int Adet { get; set; }
        public string? Aciklama { get; set; }
    }

    public class OdemeIstek
    {
        public decimal Tutar { get; set; }
        public OdemeTipi OdemeTipi { get; set; }
    }
    public class MasaEkleIstek
    {
        public string MasaNo { get; set; }
    }
    public class KisiSayisiIstek
    {
        public int KisiSayisi { get; set; }
    }
}