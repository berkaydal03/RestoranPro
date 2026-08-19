using System;

namespace RestoranAPI.Models
{
    public enum UrunKategorisi
    {
        Gida, Icecek, Temizlik, Sarf, Diger
    }

    public enum Birim
    {
        Kilogram, Litre, Adet, Paket, Kutu
    }

    public enum HareketTipi
    {
        Giris, Cikis, Sayim, Zayi
    }

    public class Urun
    {
        public int UrunId { get; set; }
        public string UrunKodu { get; set; }
        public string UrunAdi { get; set; }
        public UrunKategorisi Kategori { get; set; }
        public Birim Birim { get; set; }
        public decimal MevcutMiktar { get; set; }
        public decimal KritikSeviye { get; set; }
        public decimal? BirimFiyat { get; set; }
        public int? TedarikciId { get; set; }
        public string? TedarikciAdi { get; set; }
        public bool Aktiflik { get; set; }
    }

    public class StokHareketi
    {
        public int HareketId { get; set; }
        public int UrunId { get; set; }
        public string? UrunAdi { get; set; }
        public HareketTipi HareketTipi { get; set; }
        public decimal Miktar { get; set; }
        public decimal OncekiMiktar { get; set; }
        public decimal SonrakiMiktar { get; set; }
        public DateTime Tarih { get; set; }
        public string? KullaniciAdi { get; set; }
        public string? Aciklama { get; set; }
    }

    public class Tedarikci
    {
        public int TedarikciId { get; set; }
        public string Ad { get; set; }
        public string? Telefon { get; set; }
        public bool Aktiflik { get; set; }
    }
    public class TedarikciEkleIstek
    {
        public string Ad { get; set; }
        public string? Telefon { get; set; }
    }
    public class UrunEkleIstek
    {
        public string UrunKodu { get; set; }
        public string UrunAdi { get; set; }
        public UrunKategorisi Kategori { get; set; }
        public Birim Birim { get; set; }
        public decimal BaslangicMiktari { get; set; }
        public decimal KritikSeviye { get; set; }
        public decimal? BirimFiyat { get; set; }
        public int? TedarikciId { get; set; }
    }

    public class UrunGuncelleIstek
    {
        public string UrunAdi { get; set; }
        public UrunKategorisi Kategori { get; set; }
        public Birim Birim { get; set; }
        public decimal KritikSeviye { get; set; }
        public decimal? BirimFiyat { get; set; }
        public int? TedarikciId { get; set; }
        public bool Aktiflik { get; set; }
    }

    public class StokHareketIstek
    {
        public HareketTipi HareketTipi { get; set; }
        public decimal Miktar { get; set; }
        public string? Aciklama { get; set; }
    }
}