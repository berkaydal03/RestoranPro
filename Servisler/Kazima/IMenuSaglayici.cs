using System.Collections.Generic;
using RestoranAPI.Models;

namespace RestoranAPI.Servisler.Kazima
{
    public class KazimaBaglami
    {
        public string Dil { get; set; } = "tr";
        public string ParaBirimi { get; set; } = "TRY";
        public bool PorsiyonlariAyir { get; set; } = true;
        public List<string> Rapor { get; set; } = new List<string>();
    }

    public class YakalananCevap
    {
        public string Url { get; set; }
        public string IcerikTuru { get; set; }
        public string Govde { get; set; }
    }

    public interface IMenuSaglayici
    {
        string Ad { get; }

        bool AdresiTaniyorMu(string adres);

        bool CevabiTaniyorMu(YakalananCevap cevap);

        List<CekilenUrun> Ayikla(YakalananCevap cevap, KazimaBaglami baglam);
    }
}