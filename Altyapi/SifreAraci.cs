using System.Security.Cryptography;
using System.Text;

namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// Sifre ozetleme ve dogrulama.
    ///
    /// Onceki surum duz SHA-256 kullaniyordu: tuzsuz ve tek gecisli. Tuz olmadigi
    /// icin ayni sifreyi kullanan iki kullanici ayni ozeti aliyor, tek gecis
    /// oldugu icin de saniyede milyarlarca deneme yapan kaba kuvvet saldirilarina
    /// aciktu. Artik PBKDF2-HMAC-SHA256 kullaniliyor.
    ///
    /// GECIS: Eski SHA-256 ozetleri veritabaninda duruyor ve bozulmadan
    /// dogrulanmaya devam ediyor. Kullanici dogru sifreyle giris yaptiginda
    /// ozeti sessizce PBKDF2'ye yukseltilir (bkz. GirisController). Boylece
    /// kimsenin sifresini sifirlamasi gerekmez.
    ///
    /// BICIM: pbkdf2$&lt;dongu&gt;$&lt;tuz&gt;$&lt;ozet&gt;
    /// Dongu sayisi ozetin icinde saklanir; ileride artirildiginda eski
    /// ozetler dogrulanabilir kalir.
    /// </summary>
    public class SifreAraci
    {
        private const string Onek = "pbkdf2";

        // OWASP'in PBKDF2-HMAC-SHA256 icin onerdigi deger. Giris nadir bir islem
        // oldugu icin birkac yuz milisaniyelik maliyet kabul edilebilir; ayni
        // maliyet saldirgan icin denemeyi pratikte imkansiz kilar.
        private const int DonguSayisi = 600_000;

        private const int TuzUzunlugu = 16;
        private const int OzetUzunlugu = 32;

        public static string Hashle(string sifre)
        {
            byte[] tuz = RandomNumberGenerator.GetBytes(TuzUzunlugu);
            byte[] ozet = Turet(sifre, tuz, DonguSayisi);

            return string.Join('$',
                Onek,
                DonguSayisi.ToString(),
                Convert.ToBase64String(tuz),
                Convert.ToBase64String(ozet));
        }

        public static bool Dogrula(string sifre, string kayitliOzet)
        {
            if (string.IsNullOrWhiteSpace(kayitliOzet))
            {
                return false;
            }

            if (!kayitliOzet.StartsWith(Onek + "$", StringComparison.Ordinal))
            {
                return EskiSha256Dogrula(sifre, kayitliOzet);
            }

            string[] parcalar = kayitliOzet.Split('$');

            if (parcalar.Length != 4 || !int.TryParse(parcalar[1], out int dongu))
            {
                return false;
            }

            byte[] tuz;
            byte[] beklenen;

            try
            {
                tuz = Convert.FromBase64String(parcalar[2]);
                beklenen = Convert.FromBase64String(parcalar[3]);
            }
            catch (FormatException)
            {
                return false;
            }

            byte[] hesaplanan = Turet(sifre, tuz, dongu, beklenen.Length);

            // Sabit sureli karsilastirma: normal karsilastirma ilk farkli baytta
            // durdugu icin sureden ozet hakkinda bilgi sizdirabilir.
            return CryptographicOperations.FixedTimeEquals(hesaplanan, beklenen);
        }

        /// <summary>
        /// Kayitli ozetin eski bicimde olup olmadigini soyler. Basarili girisin
        /// ardindan ozeti yukseltmek icin kullanilir.
        /// </summary>
        public static bool YukseltilmeliMi(string kayitliOzet)
        {
            return !string.IsNullOrWhiteSpace(kayitliOzet)
                && !kayitliOzet.StartsWith(Onek + "$", StringComparison.Ordinal);
        }

        private static byte[] Turet(string sifre, byte[] tuz, int dongu, int uzunluk = OzetUzunlugu)
        {
            return Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(sifre), tuz, dongu, HashAlgorithmName.SHA256, uzunluk);
        }

        /// <summary>
        /// Eski tuzsuz SHA-256 ozetleri icin geriye donuk dogrulama.
        /// Yeni ozet URETMEZ; yalnizca mevcut kayitlari dogrular.
        /// </summary>
        private static bool EskiSha256Dogrula(string sifre, string kayitliOzet)
        {
            byte[] hesaplanan = SHA256.HashData(Encoding.UTF8.GetBytes(sifre));

            byte[] beklenen;

            try
            {
                beklenen = Convert.FromBase64String(kayitliOzet);
            }
            catch (FormatException)
            {
                return false;
            }

            return CryptographicOperations.FixedTimeEquals(hesaplanan, beklenen);
        }
    }
}
