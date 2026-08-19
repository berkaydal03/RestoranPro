namespace RestoranAPI.Models
{
    public enum Gorev
    {
        Garson, Komi, KarsilamaPersoneli, MutfakPersoneli, KasaPersoneli
    }
    /// <summary>
    /// Ücret tipi yalnızca günlük ve aylık olabilir. Sayısal değerler
    /// veritabanındaki mevcut kayıtlarla uyumlu kalsın diye açıkça verilmiştir;
    /// 0 (eski Saatlik) artık kullanılmaz.
    /// </summary>
    public enum UcretTipi
    {
        Gunluk = 1,
        Aylik = 2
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