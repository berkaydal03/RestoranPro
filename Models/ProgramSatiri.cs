using System;
using System.Collections.Generic;

namespace RestoranAPI.Models
{
    public class ProgramSatiri
    {
        public string PersonelNo { get; set; }
        public string? Personel { get; set; }
        public string? Gorev { get; set; }
        public string Pazartesi { get; set; }
        public string Sali { get; set; }
        public string Carsamba { get; set; }
        public string Persembe { get; set; }
        public string Cuma { get; set; }
        public string Cumartesi { get; set; }
        public string Pazar { get; set; }
        
    }

    public class ProgramKaydetIstek
    {
        public DateTime HaftaBaslangic { get; set; }
        public List<ProgramSatiri> Satirlar { get; set; }
    }
}