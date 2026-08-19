using System;
using System.Collections.Generic;
using RestoranAPI.Models;
using RestoranAPI.Depolar;

namespace RestoranAPI.Servisler
{
    public class MenuIceAktarimServisi
    {
        private MenuDeposu menuDeposu;

        public MenuIceAktarimServisi(MenuDeposu gelenDepo)
        {
            menuDeposu = gelenDepo;
        }

        public IceAktarimSonucu Aktar(IceAktarimIstek istek)
        {
            var sonuc = new IceAktarimSonucu();

            if (istek.Urunler == null || istek.Urunler.Count == 0)
            {
                sonuc.Detaylar.Add("Aktarılacak ürün bulunamadı.");
                return sonuc;
            }

            int sira = 1;

            foreach (var urun in istek.Urunler)
            {
                if (string.IsNullOrWhiteSpace(urun.Ad))
                {
                    sonuc.Hatali = sonuc.Hatali + 1;
                    sonuc.Detaylar.Add("Adı boş bir kayıt atlandı.");
                    continue;
                }

                if (!urun.Fiyat.HasValue || urun.Fiyat.Value <= 0)
                {
                    sonuc.Hatali = sonuc.Hatali + 1;
                    sonuc.Detaylar.Add(urun.Ad + " · geçerli fiyat bulunamadı, atlandı.");
                    continue;
                }

                string kod = KodUret(istek.KodOneki, sira);

                while (menuDeposu.KodVarMi(kod))
                {
                    sira = sira + 1;
                    kod = KodUret(istek.KodOneki, sira);
                }

                if (istek.MevcutlariAtla && AyniAdVarMi(urun.Ad))
                {
                    sonuc.Atlanan = sonuc.Atlanan + 1;
                    sonuc.Detaylar.Add(urun.Ad + " · aynı adda ürün zaten var, atlandı.");
                    continue;
                }

                var menuUrun = new MenuUrun
                {
                    MenuKodu = kod,
                    Ad = KisaltmaYap(urun.Ad, 100),
                    Kategori = KategoriEsle(urun.Kategori),
                    SatisFiyati = urun.Fiyat.Value,
                    Aciklama = string.IsNullOrWhiteSpace(urun.Aciklama)
                        ? null
                        : KisaltmaYap(urun.Aciklama, 300)
                };

                menuDeposu.MenuEkle(menuUrun);

                sonuc.Eklenen = sonuc.Eklenen + 1;
                sonuc.Detaylar.Add(kod + " · " + menuUrun.Ad + " · " + menuUrun.SatisFiyati.ToString("0.00") + " ₺");

                sira = sira + 1;
            }

            return sonuc;
        }

        private string KodUret(string onek, int sira)
        {
            string temizOnek = string.IsNullOrWhiteSpace(onek) ? "M" : onek.Trim();
            return temizOnek + "-" + sira.ToString("000");
        }

        private bool AyniAdVarMi(string ad)
        {
            var mevcut = menuDeposu.SayfaliGetir(null, ad, 1, 5);

            foreach (var m in mevcut.Kayitlar)
            {
                if (string.Equals(m.Ad, ad, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private string KisaltmaYap(string metin, int uzunluk)
        {
            if (string.IsNullOrEmpty(metin))
            {
                return metin;
            }

            string temiz = metin.Trim();

            if (temiz.Length <= uzunluk)
            {
                return temiz;
            }

            return temiz.Substring(0, uzunluk);
        }

        private MenuKategorisi KategoriEsle(string kategoriMetni)
        {
            if (string.IsNullOrWhiteSpace(kategoriMetni))
            {
                return MenuKategorisi.Diger;
            }

            string k = kategoriMetni.ToLower();

            if (k.Contains("başlangıç") || k.Contains("baslangic") || k.Contains("starter")
                || k.Contains("meze") || k.Contains("salata") || k.Contains("çorba") || k.Contains("corba"))
            {
                return MenuKategorisi.Baslangic;
            }

            if (k.Contains("tatlı") || k.Contains("tatli") || k.Contains("dessert"))
            {
                return MenuKategorisi.Tatli;
            }

            if (k.Contains("kahve") || k.Contains("çay") || k.Contains("cay")
                || k.Contains("sıcak") || k.Contains("sicak") || k.Contains("hot"))
            {
                return MenuKategorisi.SicakIcecek;
            }

            if (k.Contains("içecek") || k.Contains("icecek") || k.Contains("drink")
                || k.Contains("soğuk") || k.Contains("soguk") || k.Contains("beverage"))
            {
                return MenuKategorisi.SogukIcecek;
            }

            if (k.Contains("ana") || k.Contains("main") || k.Contains("et")
                || k.Contains("steak") || k.Contains("burger") || k.Contains("kebap"))
            {
                return MenuKategorisi.AnaYemek;
            }

            return MenuKategorisi.Diger;
        }
    }
}