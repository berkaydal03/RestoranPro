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