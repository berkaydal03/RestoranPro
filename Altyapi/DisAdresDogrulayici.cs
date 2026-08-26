using System.Net;
using System.Net.Sockets;

namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// Menu ice aktarim modulunun acacagi adresleri denetler.
    ///
    /// SORUN: Modul, istekle gelen adresi dogrudan Playwright'a veriyordu.
    /// Tarayici sunucunun ICINDE calistigi icin, verilen adres neresi olursa
    /// olsun sunucunun agindan aciliyordu. Yani uc, "sunucuya istedigim yere
    /// istek attirma" araci haline geliyordu:
    ///
    ///   file:///etc/passwd            -> sunucudaki dosyalari okur
    ///   http://169.254.169.254/...    -> bulut saglayicisinin kimlik bilgileri
    ///   http://veritabani:1433        -> disaridan erisilemeyen ic servisler
    ///   http://localhost:8080/api/... -> uygulamanin kendisi
    ///
    /// Uc yalnizca Admin rolune acik; bu riski azaltir ama kaldirmaz. Yonetici
    /// hesabi ele gecirilirse ya da yonetici kandirilirsa (bir "menu adresi"
    /// gonderilerek) saldirgan sunucunun ic agina ulasir.
    ///
    /// COZUM: Adres tarayiciya verilmeden ONCE burada denetlenir. Yalnizca
    /// http/https semasina ve yalnizca genel internet adreslerine izin verilir.
    ///
    /// SINIR: Ad cozumlemesi denetim aninda yapilir. Bir alan adi denetimden
    /// hemen sonra ic bir adrese donusturulurse (DNS yeniden baglama) bu kontrol
    /// yakalamaz. Tam koruma icin isteklerin agda da sinirlanmasi gerekir;
    /// buradaki denetim, pratikteki saldirilarin tamamina yakinini keser.
    /// </summary>
    public static class DisAdresDogrulayici
    {
        public static bool Gecerli(string? adres, out string hata)
        {
            hata = "";

            if (string.IsNullOrWhiteSpace(adres))
            {
                hata = "Adres bos.";
                return false;
            }

            if (!Uri.TryCreate(adres, UriKind.Absolute, out Uri? uri))
            {
                hata = "Adres tam bir URL degil: " + adres;
                return false;
            }

            // file://, ftp://, data: gibi semalar tarayicida cok farkli seyler
            // yapar; menu sayfasi icin gerekli olan yalnizca http ve https.
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                hata = "Yalnizca http ve https adreslerine izin veriliyor: " + uri.Scheme;
                return false;
            }

            // http://kullanici:sifre@sunucu gibi adresler kimlik bilgisini
            // kayitlara ve ekran goruntulerine tasir.
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                hata = "Adres kimlik bilgisi icermemeli.";
                return false;
            }

            IPAddress[] adresler;

            try
            {
                // Alan adi ise cozumlenir, IP ise oldugu gibi kullanilir.
                adresler = IPAddress.TryParse(uri.DnsSafeHost, out IPAddress? tekil)
                    ? new[] { tekil }
                    : Dns.GetHostAddresses(uri.DnsSafeHost);
            }
            catch (Exception)
            {
                hata = "Adres cozumlenemedi: " + uri.DnsSafeHost;
                return false;
            }

            if (adresler.Length == 0)
            {
                hata = "Adres cozumlenemedi: " + uri.DnsSafeHost;
                return false;
            }

            // TEK BIR ic adres bile yeterli sebeptir. Bir ad hem genel hem ic
            // adrese cozumlenebilir; tarayicinin hangisini sececegi garanti
            // degildir, o yuzden "hepsi genel olmali" araniyor.
            foreach (var ip in adresler)
            {
                if (IcAgAdresiMi(ip))
                {
                    hata = "Adres sunucunun kendi agina isaret ediyor (" + ip + "). " +
                           "Yalnizca genel internet adresleri kullanilabilir.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Hedef adresi ve varsa gezinme adimlarinin tamamini denetler.
        /// Tarayici acilmadan ONCE cagrilir: gecersiz bir adres icin bir
        /// Chromium surecinin baslatilmasinin anlami yok.
        /// </summary>
        public static bool TumuGecerli(
            string hedefAdres, IEnumerable<string?>? gezinmeAdimlari, out string hata)
        {
            if (!Gecerli(hedefAdres, out hata))
            {
                return false;
            }

            if (gezinmeAdimlari == null)
            {
                return true;
            }

            foreach (string? araAdres in gezinmeAdimlari)
            {
                if (string.IsNullOrWhiteSpace(araAdres))
                {
                    continue;
                }

                if (!Gecerli(araAdres, out hata))
                {
                    hata = "Gezinme adimi reddedildi. " + hata;
                    return false;
                }
            }

            return true;
        }

        private static bool IcAgAdresiMi(IPAddress ip)
        {
            // ::ffff:10.0.0.1 gibi IPv6'ya gomulu IPv4 adresleri, IPv4 kurallari
            // uygulanmadan gecerdi.
            if (ip.IsIPv4MappedToIPv6)
            {
                ip = ip.MapToIPv4();
            }

            if (IPAddress.IsLoopback(ip))
            {
                return true;
            }

            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = ip.GetAddressBytes();

                return b[0] == 0                                  // 0.0.0.0/8
                    || b[0] == 10                                 // 10.0.0.0/8
                    || (b[0] == 100 && b[1] >= 64 && b[1] <= 127) // 100.64.0.0/10
                    || b[0] == 127                                // 127.0.0.0/8
                    || (b[0] == 169 && b[1] == 254)               // 169.254.0.0/16
                    || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)  // 172.16.0.0/12
                    || (b[0] == 192 && b[1] == 168)               // 192.168.0.0/16
                    || (b[0] == 192 && b[1] == 0 && b[2] == 0)    // 192.0.0.0/24
                    || b[0] >= 224;                               // coklu gonderim ve ayrilmis
            }

            if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            {
                byte[] b = ip.GetAddressBytes();

                return ip.IsIPv6LinkLocal
                    || ip.IsIPv6SiteLocal
                    || ip.IsIPv6Multicast
                    || (b[0] & 0xFE) == 0xFC                      // fc00::/7 benzersiz yerel
                    || ip.Equals(IPAddress.IPv6Any);
            }

            // Taninmayan aile: guvenli taraf reddetmektir.
            return true;
        }
    }
}
