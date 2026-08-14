using System.Text.Json;

namespace RestoranAPI.Altyapi
{
    public class HataYakalayici
    {
        private readonly RequestDelegate sonraki;
        private readonly ILogger<HataYakalayici> gunlukcu;

        public HataYakalayici(RequestDelegate gelenSonraki, ILogger<HataYakalayici> gelenGunlukcu)
        {
            sonraki = gelenSonraki;
            gunlukcu = gelenGunlukcu;
        }

        public async Task InvokeAsync(HttpContext baglam)
        {
            try
            {
                await sonraki(baglam);
            }
            catch (Exception hata)
            {
                gunlukcu.LogError(hata, "İşlenmeyen hata oluştu. Yol: {Yol}", baglam.Request.Path);

                baglam.Response.StatusCode = 500;
                baglam.Response.ContentType = "application/json";

                var cevap = new
                {
                    hata = "Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin."
                };

                await baglam.Response.WriteAsync(JsonSerializer.Serialize(cevap));
            }
        }
    }
}