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

        
        public List<Masa> UygunMasalariGetir(int kisiSayisi, DateTime rezZaman)
        {
            return masaAtama.UygunOlanMasalariGetir(masaDeposu.TumunuGetir(), rezervasyonDeposu.TumunuGetir(), kisiSayisi, rezZaman);
        }


        public Rezervasyon RezervasyonOlustur(string adSoyad, string telNo, int kisiSayisi,DateTime rezZaman, string ozelNot, string secilenMasaNo, RezervasyonKaynagi kaynak)
        {
            return rezervasyonDeposu.KilitliOlustur(masaDeposu, adSoyad, telNo, kisiSayisi,
                rezZaman, ozelNot, secilenMasaNo, kaynak);
        }


        public bool ZamanGuncelle(Rezervasyon rez, DateTime yeniZaman)
        {
            List<Masa> uygunMasalar = masaDeposu.UygunMasalariGetir(rez.KisiSayisi, yeniZaman, rez.RezNo);

            if (uygunMasalar.Count == 0)
            {
                return false;
            }

            rez.RezZaman = yeniZaman;
            rez.AtananMasaNo = uygunMasalar.First().MasaNo;

            rezervasyonDeposu.RezervasyonGuncelle(rez);
            return true;
        }

        public bool KisiSayisiGuncelle(Rezervasyon rez, int yeniKisiSayisi)
        {
            List<Masa> uygunMasalar = masaDeposu.UygunMasalariGetir(yeniKisiSayisi, rez.RezZaman, rez.RezNo);

            if (uygunMasalar.Count == 0)
            {
                return false;
            }

            rez.KisiSayisi = yeniKisiSayisi;
            rez.AtananMasaNo = uygunMasalar.First().MasaNo;

            rezervasyonDeposu.RezervasyonGuncelle(rez);
            return true;
        }
    }
}