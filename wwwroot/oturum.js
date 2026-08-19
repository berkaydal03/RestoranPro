let aktifKullanici = null;

const menuYapisi = [
    {
        etiket: 'Ana Sayfa',
        sayfa: 'index',
        ikon: '🏠'
    },
    {
        etiket: 'Operasyon',
        ikon: '🍽️',
        altlar: [
            { etiket: 'Kasiyer Ekranı', sayfa: 'kasiyer', ikon: '💳' },
            { etiket: 'Yeni Rezervasyon', sayfa: 'yeni-rezervasyon', ikon: '📝' },
            { etiket: 'Rezervasyonlar', sayfa: 'rezervasyonlar', ikon: '📋' },
            { etiket: 'Masa Haritası', sayfa: 'masa-haritasi', ikon: '🗺️' }
        ]
    },
    {
        etiket: 'Tanımlar',
        ikon: '⚙️',
        altlar: [
            { etiket: 'Masalar', sayfa: 'masalar', ikon: '🪑' },
            { etiket: 'Menü', sayfa: 'menu', ikon: '📖' },
            { etiket: 'Stok', sayfa: 'stok', ikon: '📦' },
            { etiket: 'Stok Hareketleri', sayfa: 'stok-hareketleri', ikon: '📊' }
        ]
    },
    {
        etiket: 'Personel',
        ikon: '👥',
        altlar: [
            { etiket: 'Personeller', sayfa: 'personeller', ikon: '👤' },
            { etiket: 'Haftalık Program', sayfa: 'haftalik-program', ikon: '📅' },
            { etiket: 'Puantaj', sayfa: 'puantaj', ikon: '⏱️' }
        ]
    },
    {
        etiket: 'Finans',
        ikon: '💰',
        altlar: [
            { etiket: 'Giderler', sayfa: 'giderler', ikon: '🧾' },
            { etiket: 'Yönetim Raporları', sayfa: 'yonetim', ikon: '📈' }
        ]
    },
    {
        etiket: 'Sistem',
        ikon: '🔐',
        altlar: [
            { etiket: 'Kullanıcılar', sayfa: 'kullanicilar', ikon: '🔑' }
        ]
    }
];

const yetkiListesi = {
    'Admin': ['index', 'kasiyer', 'yeni-rezervasyon', 'rezervasyonlar', 'detay', 'masa-haritasi',
        'masalar', 'menu', 'stok', 'stok-hareketleri',
        'personeller', 'haftalik-program', 'giderler', 'yonetim', 'kullanicilar', 'puantaj'],

    'Kasiyer': ['index', 'kasiyer', 'yeni-rezervasyon', 'rezervasyonlar', 'detay', 'masa-haritasi',
        'masalar', 'menu', 'stok', 'stok-hareketleri'],

    'Muhasebe': ['index', 'kasiyer', 'yeni-rezervasyon', 'rezervasyonlar', 'detay', 'masa-haritasi',
        'masalar', 'menu', 'stok', 'stok-hareketleri',
        'personeller', 'giderler', 'yonetim', 'puantaj'],

    'IK': ['index', 'personeller', 'haftalik-program', 'puantaj']
};

async function oturumKontrol() {
    const cevap = await fetch('/api/giris/oturum');

    if (!cevap.ok) {
        window.location.href = 'login.html';
        return;
    }

    aktifKullanici = await cevap.json();

    menuyuOlustur();
    sayfaYetkisiKontrol();
    anaSayfaKutulariniAyarla();
    karsilamaYaz();

    if (typeof oturumHazir === 'function') {
        oturumHazir();
    }
}

function izinliSayfalar() {
    return yetkiListesi[aktifKullanici.rol] || [];
}

function buSayfa() {
    return window.location.pathname.split('/').pop().replace('.html', '');
}

function menuyuOlustur() {
    const kap = document.querySelector('.ustMenu');

    if (kap === null) {
        return;
    }

    const izinliler = izinliSayfalar();
    const aktifSayfa = buSayfa();

    let html = '<div class="menuLinkler">';

    for (const oge of menuYapisi) {
        if (oge.altlar === undefined) {
            if (!izinliler.includes(oge.sayfa)) {
                continue;
            }

            const aktifMi = aktifSayfa === oge.sayfa ? ' aktif' : '';
            html += '<a href="' + oge.sayfa + '.html" class="menuLink' + aktifMi + '">' +
                oge.ikon + ' ' + oge.etiket + '</a>';
            continue;
        }

        const gorunurAltlar = oge.altlar.filter(a => izinliler.includes(a.sayfa));

        if (gorunurAltlar.length === 0) {
            continue;
        }

        const grupAktif = gorunurAltlar.some(a => a.sayfa === aktifSayfa) ? ' aktif' : '';

        html += '<div class="menuGrup">';
        html += '<button class="menuLink menuGrupBaslik' + grupAktif + '">' +
            oge.ikon + ' ' + oge.etiket + ' <span class="menuOk">▾</span></button>';
        html += '<div class="menuAcilir">';

        for (const alt of gorunurAltlar) {
            const altAktif = aktifSayfa === alt.sayfa ? ' aktif' : '';
            html += '<a href="' + alt.sayfa + '.html" class="menuAltLink' + altAktif + '">' +
                alt.ikon + ' ' + alt.etiket + '</a>';
        }

        html += '</div></div>';
    }

    html += '</div>';

    html +=
        '<div class="kullaniciKutusu">' +
        '<span class="kullaniciAd">' + aktifKullanici.adSoyad + '</span>' +
        '<span class="kullaniciRol">' + aktifKullanici.rol + '</span>' +
        '<button class="cikisButon" onclick="cikisYap()">Çıkış</button>' +
        '</div>';

    kap.innerHTML = html;
}

function sayfaYetkisiKontrol() {
    const sayfa = buSayfa();

    if (sayfa === '' || sayfa === 'login') {
        return;
    }

    if (izinliSayfalar().includes(sayfa)) {
        return;
    }

    uyariPopup(
        'Yetkiniz Bulunmuyor',
        'Bu sayfayı görüntüleme yetkiniz bulunmamaktadır. Ana sayfaya yönlendirileceksiniz.',
        function () {
            window.location.href = 'index.html';
        }
    );
}

function anaSayfaKutulariniAyarla() {
    const kutular = document.querySelectorAll('.kutular .kutu');

    if (kutular.length === 0) {
        return;
    }

    const izinliler = izinliSayfalar();

    for (const kutu of kutular) {
        const sayfa = kutu.getAttribute('href').replace('.html', '');

        if (!izinliler.includes(sayfa)) {
            kutu.style.display = 'none';
        }
    }
}

function karsilamaYaz() {
    const adAlani = document.getElementById('karsilamaAd');

    if (adAlani === null) {
        return;
    }

    adAlani.textContent = 'Hoş geldiniz, ' + aktifKullanici.adSoyad;
    document.getElementById('karsilamaRol').textContent = aktifKullanici.rol;
}

function cikisYap() {
    onayIste('Oturumu kapatmak istediğinize emin misiniz?', cikisiUygula);
}

async function cikisiUygula() {
    await fetch('/api/giris/cikis', { method: 'POST' });
    window.location.href = 'login.html';
}

oturumKontrol();