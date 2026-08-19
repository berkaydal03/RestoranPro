using System;
using System.Collections.Generic;

namespace RestoranAPI.Models
{
    public enum MenuKategorisi
    {
        Baslangic, AnaYemek, Tatli, SicakIcecek, SogukIcecek, Diger
    }

    public class MenuUrun
    {
        public int MenuUrunId { get; set; }
        public string MenuKodu { get; set; }
        public string Ad { get; set; }
        public MenuKategorisi Kategori { get; set; }
        public decimal SatisFiyati { get; set; }
        public string? Aciklama { get; set; }
        public int? HazirlamaSuresi { get; set; }
        public bool Aktiflik { get; set; }

        public decimal Maliyet { get; set; }
        public decimal KarMarji { get; set; }
        public int MalzemeSayisi { get; set; }
        public bool StokYeterli { get; set; }
    }

    public class ReceteSatiri
    {
        public int ReceteId { get; set; }
        public int MenuUrunId { get; set; }
        public int UrunId { get; set; }
        public string? UrunKodu { get; set; }
        public string? UrunAdi { get; set; }
        public string? Birim { get; set; }
        public decimal Miktar { get; set; }
        public decimal? BirimFiyat { get; set; }
        public decimal SatirMaliyeti { get; set; }
        public decimal MevcutStok { get; set; }
    }

    public class MenuUrunEkleIstek
    {
        public string MenuKodu { get; set; }
        public string Ad { get; set; }
        public MenuKategorisi Kategori { get; set; }
        public decimal SatisFiyati { get; set; }
        public string? Aciklama { get; set; }
        public int? HazirlamaSuresi { get; set; }
    }

    public class MenuUrunGuncelleIstek
    {
        public string Ad { get; set; }
        public MenuKategorisi Kategori { get; set; }
        public decimal SatisFiyati { get; set; }
        public string? Aciklama { get; set; }
        public int? HazirlamaSuresi { get; set; }
        public bool Aktiflik { get; set; }
    }

    public class ReceteKaydetIstek
    {
        public List<ReceteMalzemeIstek> Malzemeler { get; set; }
    }

    public class ReceteMalzemeIstek
    {
        public string UrunKodu { get; set; }
        public decimal Miktar { get; set; }
    }
    public class UretimPlaniIstek
    {
        public List<UretimKalemi> Kalemler { get; set; }
    }

    public class UretimKalemi
    {
        public string MenuKodu { get; set; }
        public int Porsiyon { get; set; }
    }
}