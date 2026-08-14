using System;

namespace RestoranAPI.Models
{
    public class AuditKayit
    {
        public int LogId { get; set; }
        public DateTime Tarih { get; set; }
        public string KullaniciAdi { get; set; }
        public string Rol { get; set; }
        public string Islem { get; set; }
        public string Varlik { get; set; }
        public string KayitNo { get; set; }
        public string Detay { get; set; }
    }
}