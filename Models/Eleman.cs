namespace RestoranAPI.Models
{
    public enum Gorev
    {
        Garson, Komi, KarsilamaPersoneli, MutfakPersoneli, KasaPersoneli
    }

    public class Eleman
    {
        public string PersonelNo { get; set; }
        public string AdSoyad { get; set; }
        public Gorev gorev { get; set; }
        public bool CalismaDurumu { get; set; }
    }
}