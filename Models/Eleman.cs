namespace RestoranAPI.Models
{
    public enum Gorev
    {
        Garson, Komi, KarsilamaPersoneli, MutfakPersoneli, KasaPersoneli
    }
    public enum UcretTipi
    {
        Saatlik, Gunluk, Aylik
    }
    public class Eleman
    {
        public string PersonelNo { get; set; }
        public string AdSoyad { get; set; }
        public Gorev gorev { get; set; }
        public bool CalismaDurumu { get; set; }
        public UcretTipi UcretTipi { get; set; }
        public decimal UcretTutari { get; set; }
    }
}