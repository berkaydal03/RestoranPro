/* =============================================================================
   XSS KORUMASI

   Arayüz tabloları innerHTML ile kuruluyor. Kullanıcının girdiği bir metin
   (rezervasyon adı, özel not, ürün adı...) kaçışlanmadan araya konursa,
   içindeki HTML tarayıcıda ÇALIŞIR. Bir kasiyerin rezervasyon adına gömdüğü
   script, o listeyi açan yöneticinin oturumunda çalışır — yani rol sınırını
   aşan bir açık.

   Bu dosya iki kaçışlama sağlar; hangisinin kullanılacağı BAĞLAMA bağlıdır.
   ============================================================================= */


/* -----------------------------------------------------------------------------
   CSRF TOKEN'ININ İSTEKLERE EKLENMESİ

   Sunucu, sayfa yüklenirken XSRF-TOKEN çerezini kuruyor. Güvensiz her istekte
   (POST/PUT/DELETE/PATCH) bu değerin X-CSRF-TOKEN başlığında geri gelmesi
   gerekiyor. Başka bir kökendeki sayfa çerezi okuyamadığı için bu başlığı
   üretemez; korumanın dayandığı nokta bu.

   Uygulamada onlarca fetch çağrısı var. Hepsini tek tek değiştirmek yerine
   fetch'in kendisi sarmalanıyor: tek yerde, unutma ihtimali olmadan.
   ----------------------------------------------------------------------------- */
(function () {
    var asilFetch = window.fetch;

    var guvensizYontemler = ['POST', 'PUT', 'DELETE', 'PATCH'];

    function csrfTokeni() {
        var parcalar = document.cookie.split('; ');

        for (var i = 0; i < parcalar.length; i++) {
            if (parcalar[i].indexOf('XSRF-TOKEN=') === 0) {
                return decodeURIComponent(parcalar[i].substring('XSRF-TOKEN='.length));
            }
        }

        return null;
    }

    window.fetch = function (girdi, ayarlar) {
        ayarlar = ayarlar || {};

        var yontem = (ayarlar.method || 'GET').toUpperCase();

        if (guvensizYontemler.indexOf(yontem) !== -1) {
            var token = csrfTokeni();

            if (token) {
                // Headers nesnesi de düz nesne de gelebilir; ikisini de destekle.
                if (ayarlar.headers instanceof Headers) {
                    ayarlar.headers.set('X-CSRF-TOKEN', token);
                } else {
                    var yeni = {};

                    for (var anahtar in (ayarlar.headers || {})) {
                        yeni[anahtar] = ayarlar.headers[anahtar];
                    }

                    yeni['X-CSRF-TOKEN'] = token;
                    ayarlar.headers = yeni;
                }
            }
        }

        return asilFetch.call(window, girdi, ayarlar);
    };
})();


/**
 * HTML metin ve öznitelik bağlamı için kaçışlar.
 *
 *     satir.innerHTML = '<td>' + guvenli(rez.adSoyad) + '</td>';
 *
 * & işareti İLK sırada değiştirilmeli; sonra değiştirilirse kendi ürettiğimiz
 * varlıkların & işaretlerini de bozardık (&lt; -> &amp;lt;).
 */
function guvenli(deger) {
    if (deger === null || deger === undefined) {
        return '';
    }

    return String(deger)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}


/**
 * onclick gibi ÖZNİTELİK İÇİNDEKİ JAVASCRIPT bağlamı için kaçışlar.
 *
 *     '<button onclick="sil(\'' + guvenliJs(u.urunKodu) + '\')">'
 *
 * Burada tek başına guvenli() YETMEZ. Sebebi: HTML çözümleyici öznitelik
 * değerini JavaScript'e vermeden ÖNCE varlıkları çözer. Yani &#39; tekrar '
 * hâline gelir ve tırnaktan kaçış mümkün olur:
 *
 *     kod = "a'); alert(1); //"
 *     guvenli(kod)   -> a&#39;); alert(1); //
 *     çözümleyici    -> sil('a'); alert(1); //')     ← ÇALIŞIR
 *
 * Bu yüzden önce JavaScript dizgi bağlamı için kaçışlanır (ters bölü ve tek
 * tırnak), sonra sonuç HTML için kaçışlanır. Çözümleyici &#39; -> ' yaptığında
 * JavaScript \' yani kaçışlanmış tırnak görür ve dizgiden çıkılamaz.
 */
/**
 * href / src gibi URL bağlamı için kaçışlar.
 *
 *     '<a href="detay.html?rezNo=' + guvenliUrl(rez.rezNo) + '">'
 *
 * Önce URL kodlaması yapılır (değerin sorgu dizgisinden çıkıp başka parametre
 * eklemesini engeller), sonra sonuç öznitelik bağlamı için kaçışlanır.
 */
function guvenliUrl(deger) {
    if (deger === null || deger === undefined) {
        return '';
    }

    return guvenli(encodeURIComponent(String(deger)));
}


function guvenliJs(deger) {
    if (deger === null || deger === undefined) {
        return '';
    }

    var jsKacisli = String(deger)
        .replace(/\\/g, '\\\\')
        .replace(/'/g, "\\'")
        .replace(/\r/g, '\\r')
        .replace(/\n/g, '\\n');

    return guvenli(jsKacisli);
}
