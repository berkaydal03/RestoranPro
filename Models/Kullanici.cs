namespace RestoranAPI.Models
{
    public enum Rol
    {
        Admin, Kasiyer, Muhasebe, IK
    }

    public class Kullanici
    {
        public int KullaniciId { get; set; }
        public string KullaniciAdi { get; set; }
        public string SifreHash { get; set; }
        public string AdSoyad { get; set; }
        public Rol Rol { get; set; }
        public bool Aktiflik { get; set; }
    }

    public class GirisIstek
    {
        public string KullaniciAdi { get; set; }
        public string Sifre { get; set; }
    }
    public class KullaniciEkleIstek
    {
        public string KullaniciAdi { get; set; }
        public string Sifre { get; set; }
        public string AdSoyad { get; set; }
        public Rol Rol { get; set; }
    }
    public class DurumIstek
    {
        public bool Aktiflik { get; set; }
    }
}