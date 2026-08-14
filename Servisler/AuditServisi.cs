using RestoranAPI.Models;
using RestoranAPI.Depolar;

namespace RestoranAPI.Servisler
{
    public class AuditServisi
    {
        private AuditDeposu auditDeposu;
        private IHttpContextAccessor baglamErisim;

        public AuditServisi(AuditDeposu gelenDepo, IHttpContextAccessor gelenBaglam)
        {
            auditDeposu = gelenDepo;
            baglamErisim = gelenBaglam;
        }

        public void Yaz(string islem, string varlik, string kayitNo, string detay)
        {
            var oturum = baglamErisim.HttpContext?.Session;

            var kayit = new AuditKayit();
            kayit.KullaniciAdi = oturum?.GetString("KullaniciAdi");
            kayit.Rol = oturum?.GetString("Rol");
            kayit.Islem = islem;
            kayit.Varlik = varlik;
            kayit.KayitNo = kayitNo;
            kayit.Detay = detay;

            auditDeposu.Ekle(kayit);
        }
    }
}