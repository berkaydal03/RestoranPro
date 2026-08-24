using RestoranAPI.Depolar;
using RestoranAPI.Models;

namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// Bos bir kuruluma ilk yonetici hesabini olusturur.
    ///
    /// Sorun: uretimde /api/giris/kurulum ucu kapalidir (sabit sifreler kullanir)
    /// ve kullanici-ekle ucu zaten bir Admin oturumu ister. Yeni kurulan bir
    /// sisteme hicbir sekilde giris yapilamaz.
    ///
    /// Cozum: acilista, YALNIZCA kullanici tablosu bosken, ortam degiskeninden
    /// gelen bilgilerle tek bir Admin olusturulur. Sifre hicbir dosyada durmaz,
    /// kurulum betiginden verilir ve ikinci acilista bu adim kendiliginden
    /// devre disi kalir.
    /// </summary>
    public static class IlkYoneticiKurulumu
    {
        private const int AsgariSifreUzunlugu = 8;

        public static void Uygula(
            IConfiguration yapilandirma, KullaniciDeposu kullaniciDeposu, ILogger gunlukcu)
        {
            // Tabloda kullanici varsa bu adimin isi yok. Mevcut bir kurulumda
            // hesap olusturmaya kalkmak, sessizce arka kapi acmak olurdu.
            if (kullaniciDeposu.HicKullaniciVarMi())
            {
                return;
            }

            string? kullaniciAdi = yapilandirma["IlkYonetici:KullaniciAdi"];
            string? sifre = yapilandirma["IlkYonetici:Sifre"];
            string adSoyad = yapilandirma["IlkYonetici:AdSoyad"] ?? "Yonetici";

            if (string.IsNullOrWhiteSpace(kullaniciAdi) || string.IsNullOrWhiteSpace(sifre))
            {
                // Uygulama yine de acilir: veritabani birazdan bir yedekten geri
                // yuklenecek olabilir. Ancak bu haliyle sisteme GIRILEMEZ, o
                // yuzden uyari gozden kacmayacak bicimde yazilir.
                gunlukcu.LogWarning(
                    "SISTEMDE HIC KULLANICI YOK ve ilk yonetici bilgileri tanimli degil. " +
                    "Bu haliyle sisteme giris yapilamaz. Olusturmak icin su ortam " +
                    "degiskenlerini verip uygulamayi yeniden baslatin: " +
                    "IlkYonetici__KullaniciAdi ve IlkYonetici__Sifre " +
                    "(sifre en az {Uzunluk} karakter olmalidir).",
                    AsgariSifreUzunlugu);

                return;
            }

            if (sifre.Length < AsgariSifreUzunlugu)
            {
                // Sistemdeki en yetkili hesap; zayif sifreyle olusturulmasindansa
                // hic olusturulmamasi yeglenir.
                gunlukcu.LogWarning(
                    "Ilk yonetici olusturulmadi: sifre en az {Uzunluk} karakter olmalidir.",
                    AsgariSifreUzunlugu);

                return;
            }

            kullaniciDeposu.Ekle(new Kullanici
            {
                KullaniciAdi = kullaniciAdi,
                SifreHash = SifreAraci.Hashle(sifre),
                AdSoyad = adSoyad,
                Rol = Rol.Admin,
                Aktiflik = true
            });

            gunlukcu.LogInformation(
                "Ilk yonetici hesabi olusturuldu: {KullaniciAdi} (Admin). " +
                "Guvenlik icin ilk giristen sonra sifreyi degistirin.",
                kullaniciAdi);
        }
    }
}
