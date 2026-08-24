using System.Reflection;
using DbUp;
using Microsoft.Data.SqlClient;

namespace RestoranAPI.Altyapi
{
    /// <summary>
    /// Veritabani semasini uygulama acilisinda guncel surume tasir.
    ///
    /// Betikler Migrations klasorunde numarali dosyalar halinde durur ve derleme
    /// sirasinda assembly icine gomulur. Gomulu olmalari onemlidir: konteynerde
    /// dagitilan tek bir cikti dosyasi hem uygulamayi hem semasini tasir, yani
    /// kod ile sema surumu birbirinden ayrisamaz.
    ///
    /// DbUp uygulanan her betigi SchemaVersions tablosuna yazar ve bir daha
    /// calistirmaz. Bu yuzden yayinlanmis bir betik ASLA duzenlenmez; degisiklik
    /// her zaman yeni numarali bir betikle yapilir.
    /// </summary>
    public static class VeritabaniGocu
    {
        public static void Uygula(string baglantiMetni, ILogger gunlukcu)
        {
            if (string.IsNullOrWhiteSpace(baglantiMetni))
            {
                throw new InvalidOperationException(
                    "Veritabani baglanti metni tanimli degil. Goc uygulanamaz.");
            }

            SunucuyuBekle(baglantiMetni, gunlukcu);

            // Veritabani yoksa olusturur. Betiklerin icinde CREATE DATABASE
            // bulunmamasinin sebebi budur; olusturma islemi buraya aittir.
            EnsureDatabase.For.SqlDatabase(baglantiMetni);

            var yukseltici = DeployChanges.To
                .SqlDatabase(baglantiMetni)
                .WithScriptsEmbeddedInAssembly(
                    Assembly.GetExecutingAssembly(),
                    ad => ad.Contains(".Migrations.") && ad.EndsWith(".sql"))
                .WithTransactionPerScript()
                .LogToConsole()
                .Build();

            var bekleyenler = yukseltici.GetScriptsToExecute();

            if (bekleyenler.Count == 0)
            {
                gunlukcu.LogInformation("Veritabani semasi guncel, uygulanacak goc yok.");
                return;
            }

            gunlukcu.LogInformation(
                "{Adet} adet goc betigi uygulanacak: {Betikler}",
                bekleyenler.Count,
                string.Join(", ", bekleyenler.Select(b => b.Name)));

            var sonuc = yukseltici.PerformUpgrade();

            if (!sonuc.Successful)
            {
                // Yarim kalmis bir sema ile calismak, sessizce yanlis veri
                // uretmekten daha iyi degildir. Uygulama acilmadan durur.
                gunlukcu.LogCritical(
                    sonuc.Error,
                    "Veritabani gocu basarisiz. Basarisiz betik: {Betik}",
                    sonuc.ErrorScript?.Name ?? "(bilinmiyor)");

                throw new InvalidOperationException(
                    "Veritabani gocu basarisiz oldu, uygulama baslatilamiyor.", sonuc.Error);
            }

            gunlukcu.LogInformation("Veritabani gocu tamamlandi.");
        }

        /// <summary>
        /// SQL Server baglanti kabul edene kadar bekler.
        ///
        /// Konteyner ortaminda uygulama ile veritabani ayri servislerdir ve
        /// acilis siralari garanti degildir; SQL Server'in ilk acilisi dakikayi
        /// bulabilir. compose dosyasindaki healthcheck bunu buyuk olcude cozer
        /// ama yeniden baslatma senaryolarinda uygulama once ayaga kalkabilir.
        ///
        /// Yalnizca BAGLANTI kurulamamasi tekrar denenir. Betik icindeki bir SQL
        /// hatasi tekrar denemeyle duzelmeyecegi icin buraya dahil degildir.
        /// </summary>
        private static void SunucuyuBekle(string baglantiMetni, ILogger gunlukcu)
        {
            const int azamiDeneme = 30;
            var beklemeSuresi = TimeSpan.FromSeconds(2);

            // Hedef veritabani henuz olusmamis olabilir; sunucunun ayakta olup
            // olmadigi her zaman var olan master uzerinden sinanir.
            var kurucu = new SqlConnectionStringBuilder(baglantiMetni)
            {
                InitialCatalog = "master",
                ConnectTimeout = 5
            };

            for (int deneme = 1; deneme <= azamiDeneme; deneme++)
            {
                try
                {
                    using var baglanti = new SqlConnection(kurucu.ConnectionString);
                    baglanti.Open();

                    if (deneme > 1)
                    {
                        gunlukcu.LogInformation(
                            "SQL Server {Deneme}. denemede yanit verdi.", deneme);
                    }

                    return;
                }
                catch (SqlException) when (deneme < azamiDeneme)
                {
                    gunlukcu.LogWarning(
                        "SQL Server henuz hazir degil ({Deneme}/{Azami}). {Saniye} sn sonra tekrar denenecek.",
                        deneme, azamiDeneme, beklemeSuresi.TotalSeconds);

                    Thread.Sleep(beklemeSuresi);
                }
            }

            throw new InvalidOperationException(
                $"SQL Server {azamiDeneme} denemede yanit vermedi. Baglanti bilgilerini " +
                "ve veritabani servisinin ayakta oldugunu kontrol edin.");
        }
    }
}
