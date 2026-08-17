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


        public Rezervasyon RezervasyonOlustur(string adSoyad, string telNo, int kisiSayisi, DateTime rezZaman, string ozelNot, string secilenMasaNo)
        {
            List<Masa> uygunMasalar = masaDeposu.UygunMasalariGetir(kisiSayisi, rezZaman, null);

            if (uygunMasalar.Count == 0)
            {
                return null;
            }

            Masa secilenMasa;

            if (string.IsNullOrWhiteSpace(secilenMasaNo))
            {
                secilenMasa = uygunMasalar.First();
            }
            else
            {
                secilenMasa = uygunMasalar.FirstOrDefault(m => m.MasaNo == secilenMasaNo);

                if (secilenMasa == null)
                {
                    throw new InvalidOperationException("Seçtiğiniz masa artık uygun değil. Lütfen listeyi yenileyip tekrar deneyin.");
                }
            }

            Rezervasyon yeniRez = new Rezervasyon();
            yeniRez.AdSoyad = adSoyad;
            yeniRez.TelNo = telNo;
            yeniRez.RezZaman = rezZaman;
            yeniRez.KisiSayisi = kisiSayisi;
            yeniRez.OzelNot = ozelNot;
            yeniRez.RezDurum = Durum.Beklemede;
            yeniRez.RezSure = "2 saat";
            yeniRez.AtananMasaNo = secilenMasa.MasaNo;

            rezervasyonDeposu.Ekle(yeniRez);
            return yeniRez;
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