function toastGoster(mesaj, basarili) {
    let alan = document.getElementById('toastAlani');

    if (alan === null) {
        alan = document.createElement('div');
        alan.id = 'toastAlani';
        document.body.appendChild(alan);
    }

    const toast = document.createElement('div');
    toast.className = 'toast ' + (basarili ? 'toast-basarili' : 'toast-hata');
    toast.textContent = mesaj;
    alan.appendChild(toast);

    setTimeout(function () {
        toast.classList.add('toast-kayboluyor');
        setTimeout(function () {
            toast.remove();
        }, 300);
    }, 3000);
}
function popupGoster(baslik, satirlar) {
    const arka = document.createElement('div');
    arka.className = 'popupArka';

    let icerikMetni = '';
    for (const satir of satirlar) {
        icerikMetni = icerikMetni + '<p><b>' + satir.etiket + ':</b> ' + satir.deger + '</p>';
    }

    arka.innerHTML =
        '<div class="popupKutu">' +
        '<div class="popupBaslik">' + baslik + '</div>' +
        '<div class="popupIcerik">' + icerikMetni + '</div>' +
        '<button class="popupKapat">Tamam</button>' +
        '</div>';

    document.body.appendChild(arka);

    arka.querySelector('.popupKapat').onclick = function () {
        arka.remove();
    };
}
function butonuKilitle(buton, yukleniyorMetni) {
    buton.dataset.eskiMetin = buton.textContent;
    buton.textContent = yukleniyorMetni;
    buton.disabled = true;
}

function butonuAc(buton) {
    buton.textContent = buton.dataset.eskiMetin;
    buton.disabled = false;
}
function onayIste(mesaj, tamamFonksiyonu) {
    const arka = document.createElement('div');
    arka.className = 'popupArka';

    arka.innerHTML =
        '<div class="popupKutu">' +
        '<div class="popupBaslik onayBaslik">Onay Gerekiyor</div>' +
        '<p class="onayMesaj">' + mesaj + '</p>' +
        '<div class="onayButonlar">' +
        '<button class="btnVazgec">Vazgeç</button>' +
        '<button class="btnOnayla">Evet, Devam Et</button>' +
        '</div>' +
        '</div>';

    document.body.appendChild(arka);

    arka.querySelector('.btnVazgec').onclick = function () {
        arka.remove();
    };

    arka.querySelector('.btnOnayla').onclick = function () {
        arka.remove();
        tamamFonksiyonu();
    };
}
function alanHatali(alanId) {
    const alan = document.getElementById(alanId);
    if (alan === null) {
        return;
    }
    alan.classList.add('alanHata');
    alan.focus();

    setTimeout(function () {
        alan.classList.remove('alanHata');
    }, 2500);
}
function uyariPopup(baslik, mesaj, tamamFonksiyonu) {
    const arka = document.createElement('div');
    arka.className = 'popupArka';

    arka.innerHTML =
        '<div class="popupKutu">' +
        '<div class="uyariIkon">⛔</div>' +
        '<div class="popupBaslik onayBaslik">' + baslik + '</div>' +
        '<p class="onayMesaj">' + mesaj + '</p>' +
        '<button class="popupKapat">Tamam</button>' +
        '</div>';

    document.body.appendChild(arka);

    arka.querySelector('.popupKapat').onclick = function () {
        arka.remove();
        if (tamamFonksiyonu) {
            tamamFonksiyonu();
        }
    };
}