using Microsoft.AspNetCore.DataProtection;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;


var builder = WebApplication.CreateBuilder(args);

// Bağlantı bilgisi burada, daha hiçbir servis kurulmadan doğrulanır. Eksikse
// uygulama açılmaz ve ne yapılması gerektiğini söyleyen bir hata verir.
var veritabaniAyarlari = new RestoranAPI.Altyapi.VeritabaniAyarlari(builder.Configuration);
builder.Services.AddSingleton(veritabaniAyarlari);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddSingleton<MasaDeposu>();
builder.Services.AddSingleton<RezervasyonDeposu>();
builder.Services.AddSingleton<PersonelDeposu>();
builder.Services.AddSingleton<PersonelHesaplamaBotu>();
builder.Services.AddSingleton<RezervasyonServisi>();
builder.Services.AddSingleton<KullaniciDeposu>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<AuditDeposu>();
builder.Services.AddSingleton<AuditServisi>();
builder.Services.AddSingleton<ProgramDeposu>();
builder.Services.AddSingleton<StokDeposu>();
builder.Services.AddSingleton<MenuDeposu>();
builder.Services.AddSingleton<AdisyonDeposu>();
builder.Services.AddSingleton<GiderDeposu>();
builder.Services.AddSingleton<PuantajDeposu>();
builder.Services.AddSingleton<MenuKesifServisi>();
builder.Services.AddSingleton<MenuIceAktarimServisi>();
builder.Services.AddSingleton<MenuKazimaServisi>();
builder.Services.AddSwaggerGen();
// Oturum verisi süreç belleğinde değil veritabanında tutulur. Bellekte tutulduğu
// sürece uygulama her yeniden başladığında tüm oturumlar siliniyordu.
builder.Services.AddDistributedSqlServerCache(ayarlar =>
{
    ayarlar.ConnectionString = veritabaniAyarlari.BaglantiMetni;
    ayarlar.SchemaName = "dbo";
    ayarlar.TableName = "OturumOnbellegi";
});

// Oturum çerezlerini şifreleyen anahtarlar da veritabanına yazılır. Varsayılan
// davranışta konteyner dosya sistemine yazılıyor ve konteynerle birlikte yok
// oluyorlardı; sonuç, her güncellemede herkesin oturumdan düşmesiydi.
builder.Services.AddSingleton<Microsoft.AspNetCore.DataProtection.Repositories.IXmlRepository,
    RestoranAPI.Altyapi.SqlXmlDeposu>();

builder.Services.AddDataProtection()
    // Uygulama adı anahtar halkasının kimliğidir; değişirse eski çerezler
    // çözülemez. Bu yüzden sabitlenir.
    .SetApplicationName("RestoranPro");

builder.Services.AddOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>()
    .Configure<IServiceProvider>((ayarlar, saglayici) =>
    {
        ayarlar.XmlRepository = saglayici
            .GetRequiredService<Microsoft.AspNetCore.DataProtection.Repositories.IXmlRepository>();
    });
// Giriş ucuna hız sınırı. Şifre özeti artık PBKDF2 olduğu için tek tek deneme
// zaten pahalı, ama bu saldırganın deneme SAYISINI da sınırlar.
// NOT: Ters vekil arkasında RemoteIpAddress vekilin adresi olur; Faz 3'te
// ForwardedHeaders eklendiğinde gerçek istemci adresine göre bölümlenecek.
builder.Services.AddRateLimiter(ayarlar =>
{
    ayarlar.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    ayarlar.AddPolicy("giris", baglam =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: baglam.Connection.RemoteIpAddress?.ToString() ?? "bilinmeyen",
            factory: _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(5)
            }));
});

// CSRF korumasi. SameSite=Strict cerezi zaten buyuk olcude koruyor; token
// bundan bagimsiz ikinci katman. İstemci token'ı çerezden okuyup başlıkta
// gönderir (bkz. wwwroot/guvenlik.js).
builder.Services.AddAntiforgery(ayarlar =>
{
    ayarlar.HeaderName = "X-CSRF-TOKEN";
    // __Host- öneki kullanılmıyor: tarayıcı o öneki Secure bayrağı olmadan
    // reddeder, uygulama ise şu an HTTP dinliyor. TLS geldiğinde (Faz 3)
    // önek eklenebilir.
    ayarlar.Cookie.Name = "Csrf";
    ayarlar.Cookie.SameSite = SameSiteMode.Strict;
    ayarlar.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

builder.Services.AddSession(ayarlar =>
{
    ayarlar.IdleTimeout = TimeSpan.FromHours(8);
    ayarlar.Cookie.HttpOnly = true;
    ayarlar.Cookie.IsEssential = true;

    // CSRF'e karşı ilk ve en ucuz savunma. Strict, çerezin başka bir siteden
    // gelen isteklere hiç eklenmemesini sağlar; kötü niyetli bir sayfa
    // kullanıcının oturumuyla POST atamaz. Uygulama tek köken üzerinden
    // çalıştığı için (arayüz ve API aynı sunucuda) yan etkisi yok.
    ayarlar.Cookie.SameSite = SameSiteMode.Strict;

    // SameAsRequest: istek HTTPS ise çerez Secure işaretlenir, HTTP ise
    // işaretlenmez. Always yapılamaz çünkü konteyner şu an HTTP dinliyor;
    // TLS ters vekille geldiğinde (Faz 3) Always'e çevrilecek.
    ayarlar.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});
var app = builder.Build();

// Şema göçü, herhangi bir istek karşılanmadan önce uygulanır. Başarısız olursa
// istisna fırlatır ve uygulama açılmaz — yarım şemayla çalışmak, sessizce yanlış
// veri üretme riski taşır. Kapatmak için: "Veritabani:GocuOtomatikUygula": false
if (app.Configuration.GetValue("Veritabani:GocuOtomatikUygula", true))
{
    RestoranAPI.Altyapi.VeritabaniGocu.Uygula(
        veritabaniAyarlari.BaglantiMetni,
        app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("VeritabaniGocu"));
}

// Göçten SONRA çalışmalı: Kullanicilar tablosunun var olması gerekiyor.
// Yalnızca tablo boşsa iş yapar, mevcut kurulumlarda sessizce geçer.
RestoranAPI.Altyapi.IlkYoneticiKurulumu.Uygula(
    app.Configuration,
    app.Services.GetRequiredService<RestoranAPI.Depolar.KullaniciDeposu>(),
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("IlkYoneticiKurulumu"));

// Swagger tüm API yüzeyini kimlik doğrulaması olmadan gezilebilir kılar.
// Üretimde açık bırakmak, saldırgana uç haritasını hazır sunmak demektir.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapOpenApi();
}

app.UseMiddleware<RestoranAPI.Altyapi.HataYakalayici>();

// HTTPS yönlendirmesi mümkün olan en erken noktada olmalı: oturum çerezi
// işlendikten sonra yönlendirmek, çerezin bir kez HTTP üzerinden gidip
// gelmesine yol açar.
app.UseHttpsRedirection();

app.UseDefaultFiles();

// Statik dosyalardan ÖNCE olmalı: UseStaticFiles eşleşen dosyayı sunup zinciri
// kısa devre yapar, sonrasına konsaydı sayfa yüklenirken token çerezi hiç
// kurulmazdı.
app.UseMiddleware<RestoranAPI.Altyapi.CsrfKorumasi>();

app.UseStaticFiles();
app.UseSession();
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();

app.Run();

