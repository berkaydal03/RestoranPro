using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// Uygulamanin veritabanina gercekten erisip erisemedigini sinar.
    ///
    /// "Surec ayakta mi" sorusu yetmez: uygulama calisiyor gorunup veritabanina
    /// ulasamiyor olabilir, bu durumda her istek hata dondurur ama disaridan
    /// bakan biri her seyin yolunda oldugunu sanir. Bu yuzden saglik kontrolu
    /// gercek bir sorgu calistirir.
    /// </summary>
    public class VeritabaniSaglikKontrolu : IHealthCheck
    {
        private readonly string baglantiMetni;

        public VeritabaniSaglikKontrolu(VeritabaniAyarlari ayarlar)
        {
            baglantiMetni = ayarlar.BaglantiMetni;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext baglam, CancellationToken iptalJetonu = default)
        {
            try
            {
                var kurucu = new SqlConnectionStringBuilder(baglantiMetni)
                {
                    // Saglik kontrolu hizli cevap vermeli; uzun sureli bir
                    // bekleme, kontrolu yapan tarafi da bloke eder.
                    ConnectTimeout = 3
                };

                using var baglanti = new SqlConnection(kurucu.ConnectionString);
                await baglanti.OpenAsync(iptalJetonu);

                using var komut = new SqlCommand("SELECT 1", baglanti);
                komut.CommandTimeout = 3;
                await komut.ExecuteScalarAsync(iptalJetonu);

                return HealthCheckResult.Healthy("Veritabani erisilebilir.");
            }
            catch (Exception hata)
            {
                return HealthCheckResult.Unhealthy("Veritabanina erisilemiyor.", hata);
            }
        }
    }
}
