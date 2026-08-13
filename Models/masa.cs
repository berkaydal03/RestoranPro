namespace RestoranAPI.Models
{
    public enum Bolum
    {
        Salon, Teras, OzelAlan
    }

    public class Masa
    {
        public int Kapasite { get; set; }
        public string MasaNo { get; set; }
        public bool Aktiflik { get; set; }
        public Bolum Mekan { get; set; }
    }
}