using System;
using System.Collections.Generic;
using System.Linq;
using RestoranAPI.Models;

namespace RestoranAPI.Servisler
{
    public class PersonelHesaplamaBotu
    {
        public int GarsonBasinaMusteri = 20;
        public int GarsonBasinaKomi = 2;
        public int MinimumKarsilamaPersoneli = 1;
        public int MinimumKasaPersoneli = 1;

        public int GarsonSayisiHesapla(int musteriSayisi)
        {
            return (int)Math.Ceiling(musteriSayisi / (double)GarsonBasinaMusteri);
        }

        public int KomiSayisiHesapla(int garsonSayisi)
        {
            return (int)Math.Ceiling(garsonSayisi / (double)GarsonBasinaKomi);
        }

        public int MusteriSayisiHesapla(List<Rezervasyon> rezervasyonlar, DateTime baslangic, DateTime bitis)
        {
            return rezervasyonlar.Where(r => r.RezZaman >= baslangic && r.RezZaman <= bitis && r.RezDurum != Durum.IptalEdildi).Sum(r => r.KisiSayisi);
        }

        public int KacRezervasyonVar(List<Rezervasyon> rezervasyonlar, DateTime baslangic, DateTime bitis)
        {
            return rezervasyonlar.Where(r => r.RezZaman >= baslangic && r.RezZaman <= bitis && r.RezDurum != Durum.IptalEdildi).Count();
        }
    }
}