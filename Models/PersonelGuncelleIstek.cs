namespace RestoranAPI.Models
{
    public class PersonelGuncelleIstek
    {
        public string AdSoyad { get; set; }
        public Gorev Gorev { get; set; }
        public bool CalismaDurumu { get; set; }
        public UcretTipi UcretTipi { get; set; }
        public decimal UcretTutari { get; set; }
    }
}