let aktifKullanici = null;

async function oturumKontrol() {
    const cevap = await fetch('/api/giris/oturum');

    if (!cevap.ok) {
        window.location.href = 'login.html';
        return;
    }

    aktifKullanici = await cevap.json();

    menuyuAyarla();
    anaSayfaKutulariniAyarla();
    kullaniciBilgisiGoster();
    karsilamaYaz();
}

function menuyuAyarla() {
    const rol = aktifKullanici.rol;

    const yetkiler = {
        'Admin': ['index', 'yeni-rezervasyon', 'rezervasyonlar', 'masalar', 'masa-haritasi', 'personeller', 'haftalik-program', 'yonetim', 'detay', 'kullanicilar'],
        'Kasiyer': ['index', 'yeni-rezervasyon', 'rezervasyonlar', 'masalar', 'masa-haritasi', 'detay'],
        'Muhasebe': ['index', 'yeni-rezervasyon', 'rezervasyonlar', 'masalar', 'masa-haritasi', 'personeller', 'yonetim', 'detay'],
        'IK': ['index', 'personeller', 'haftalik-program', 'detay']
    };

    const izinliler = yetkiler[rol];
    const linkler = document.querySelectorAll('.ustMenu a');

    for (const link of linkler) {
        const sayfa = link.getAttribute('href').replace('.html', '');
        if (!izinliler.includes(sayfa)) {
            link.style.display = 'none';
        }
    }

    const buSayfa = window.location.pathname.split('/').pop().replace('.html', '');

    if (buSayfa !== '' && !izinliler.includes(buSayfa)) {
        uyariPopup(
            'Yetkiniz Bulunmuyor',
            'Bu sayfayı görüntüleme yetkiniz bulunmamaktadır. Ana sayfaya yönlendirileceksiniz.',
            function () {
                window.location.href = 'index.html';
            }
        );
    }
}

function anaSayfaKutulariniAyarla() {
    const rol = aktifKullanici.rol;

    const yetkiler = {
        'Admin': ['yeni-rezervasyon', 'rezervasyonlar', 'masalar', 'masa-haritasi', 'personeller', 'haftalik-program', 'yonetim', 'kullanicilar'],
        'Kasiyer': ['yeni-rezervasyon', 'rezervasyonlar', 'masalar', 'masa-haritasi'],
        'Muhasebe': ['yeni-rezervasyon', 'rezervasyonlar', 'masalar', 'masa-haritasi', 'personeller', 'yonetim'],
        'IK': ['personeller', 'haftalik-program']
    };

    const izinliler = yetkiler[rol];
    const kutular = document.querySelectorAll('.kutular .kutu');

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

function kullaniciBilgisiGoster() {
    const menu = document.querySelector('.ustMenu');

    if (menu === null) {
        return;
    }

    const kutu = document.createElement('div');
    kutu.className = 'kullaniciKutusu';
    kutu.innerHTML =
        '<span class="kullaniciAd">' + aktifKullanici.adSoyad + '</span>' +
        '<span class="kullaniciRol">' + aktifKullanici.rol + '</span>' +
        '<button class="cikisButon" onclick="cikisYap()">Çıkış</button>';

    menu.appendChild(kutu);
}

function cikisYap() {
    onayIste('Oturumu kapatmak istediğinize emin misiniz?', cikisiUygula);
}

async function cikisiUygula() {
    await fetch('/api/giris/cikis', { method: 'POST' });
    window.location.href = 'login.html';
}

oturumKontrol();