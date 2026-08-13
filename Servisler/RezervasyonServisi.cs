using System;
using System.Collections.Generic;
using System.Linq;
using RestoranAPI.Models;
using RestoranAPI.Depolar;

namespace RestoranAPI.Servisler
{
    public class RezervasyonServisi
    {
        private RezervasyonDeposu rezervasyonDeposu;
        private MasaDeposu masaDeposu;
        private MasaAtamaBotu masaAtama;

        public RezervasyonServisi(MasaDeposu gelenMasaDeposu, RezervasyonDeposu gelenRezervasyonDeposu, MasaAtamaBotu gelenMasaAtama)
        {
            masaDeposu = gelenMasaDeposu;
            rezervasyonDeposu = gelenRezervasyonDeposu;
            masaAtama = gelenMasaAtama;
        }

        public Rezervasyon RezervasyonOlustur(string adSoyad, string telNo, int kisiSayisi, DateTime rezZaman, string ozelNot)
        {
            List<Masa> uygunMasalar = masaAtama.UygunOlanMasalariGetir(masaDeposu.TumunuGetir(), rezervasyonDeposu.TumunuGetir(), kisiSayisi, rezZaman);

            if (uygunMasalar.Count == 0)
            {
                return null;
            }

            Masa secilenMasa = uygunMasalar.OrderBy(m => m.Kapasite).First();

            Rezervasyon yeniRez = new Rezervasyon();
            yeniRez.AdSoyad = adSoyad;
            yeniRez.TelNo = telNo;
            yeniRez.RezZaman = rezZaman;
            yeniRez.KisiSayisi = kisiSayisi;
            yeniRez.OzelNot = ozelNot;
            yeniRez.RezDurum = Durum.Beklemede;
            yeniRez.RezSure = "2 saat";
            yeniRez.AtananMasaNo = secilenMasa.MasaNo;
            yeniRez.RezNo = "R-" + (rezervasyonDeposu.Sayi() + 1);

            rezervasyonDeposu.Ekle(yeniRez);
            return yeniRez;
        }

        public bool ZamanGuncelle(Rezervasyon rez, DateTime yeniZaman)
        {
            var digerRezervasyonlar = rezervasyonDeposu.TumunuGetir()
                .Where(r => r.RezNo != rez.RezNo)
                .ToList();

            List<Masa> uygunMasalar = masaAtama.UygunOlanMasalariGetir(
                masaDeposu.TumunuGetir(), digerRezervasyonlar, rez.KisiSayisi, yeniZaman);

            if (uygunMasalar.Count == 0)
            {
                return false;
            }

            Masa secilenMasa = uygunMasalar.OrderBy(m => m.Kapasite).First();
            rez.RezZaman = yeniZaman;
            rez.AtananMasaNo = secilenMasa.MasaNo;

            rezervasyonDeposu.RezervasyonGuncelle(rez);
            return true;
        }

        public bool KisiSayisiGuncelle(Rezervasyon rez, int yeniKisiSayisi)
        {
            var digerRezervasyonlar = rezervasyonDeposu.TumunuGetir()
                .Where(r => r.RezNo != rez.RezNo)
                .ToList();

            List<Masa> uygunMasalar = masaAtama.UygunOlanMasalariGetir(
                masaDeposu.TumunuGetir(), digerRezervasyonlar, yeniKisiSayisi, rez.RezZaman);

            if (uygunMasalar.Count == 0)
            {
                return false;
            }

            Masa secilenMasa = uygunMasalar.OrderBy(m => m.Kapasite).First();
            rez.KisiSayisi = yeniKisiSayisi;
            rez.AtananMasaNo = secilenMasa.MasaNo;

            rezervasyonDeposu.RezervasyonGuncelle(rez);
            return true;
        }
    }
}