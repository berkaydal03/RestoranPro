using System;
using System.Collections.Generic;
using System.Linq;
using RestoranAPI.Models;

namespace RestoranAPI.Servisler
{
    public class MasaAtamaBotu
    {
        public List<Masa> UygunOlanMasalariGetir(List<Masa> masalar, List<Rezervasyon> rezervasyonlar, int kisiSayisi, DateTime rezZamani)
        {
            return masalar.Where(m => m.Aktiflik && m.Kapasite >= kisiSayisi && !rezervasyonlar.Any(r => r.AtananMasaNo == m.MasaNo && rezZamani < r.RezZaman.AddHours(2) && r.RezZaman < rezZamani.AddHours(2))).ToList();
        }
    }
}