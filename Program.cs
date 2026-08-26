using Microsoft.AspNetCore.DataProtection;
using Serilog;
using RestoranAPI.Depolar;
using RestoranAPI.Servisler;


var builder = WebApplication.CreateBuilder(args);

// Kayıtlar hem ekrana hem dosyaya yazılır. Yalnızca ekrana yazılsaydı konteyner
// yeniden yaratıldığında geçmiş kaybolurdu; müşteride "dün akşam ne oldu?"
// sorusunu cevaplayamazdık. Dosyalar günlük olarak ayrılır ve 30 gün saklanır.
builder.Host.UseSerilog((baglam, ayarlar) =>
{
    ayarlar
        .ReadFrom.Configuration(baglam.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
            path: Path.Combine(
                baglam.Configuration["Gunluk:Klasor"] ?? "gunlukler", "restoran-.log"),
            rollingInterval: Serilog.RollingInterval.Day,
            retainedFileCountLimit: 30,
            shared: true);
});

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
// TLS'i önündeki bir ters vekil (nginx/Caddy) sonlandırıyorsa true yapılır.
// Bu durumda uygulama HTTP görür ama istemci aslında HTTPS kullanıyordur.
// Etkisi: çerezler Secure işaretlenir ve hız sınırı vekilin adresi yerine
// gerçek istemci adresine göre bölümlenir.
bool vekilArkasinda = builder.Configuration.GetValue("Guvenlik:VekilArkasinda", false);

if (vekilArkasinda)
{
    builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(ayarlar =>
    {
        ayarlar.ForwardedHeaders =
            Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
            Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;

        // Vekil, uygulamayla aynı Docker ağında ve adresi önceden bilinmiyor.
        // Bu ayar YALNIZCA uygulama dışarıdan doğrudan erişilemezken güvenlidir;
        // aksi halde saldırgan X-Forwarded-For başlığını uydurabilir.
        ayarlar.KnownNetworks.Clear();
        ayarlar.KnownProxies.Clear();
    });
}

// Sağlık kontrolü: dışarıdan "bu uygulama iş görebiliyor mu" sorusuna cevap.
builder.Services.AddHealthChecks()
    .AddCheck<RestoranAPI.Altyapi.VeritabaniSaglikKontrolu>("veritabani");

// Giriş ucuna hız sınırı. Şifre özeti artık PBKDF2 olduğu için tek tek deneme
// zaten pahalı, ama bu saldırganın deneme SAYISINI da sınırlar.
// NOT: Ters vekil arkasında RemoteIpAddress vekilin adresi olurdu; bu yüzden
// Guvenlik:VekilArkasinda açıkken ForwardedHeaders devreye girer ve bölümleme
// gerçek istemci adresine göre yapılır.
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
    // reddeder. Vekil arkasındaki kurulumda çerez zaten Secure işaretleniyor,
    // ama aynı kod vekilsiz (sade HTTP) kurulumu da desteklemek zorunda ve
    // orada önek girişi tamamen bozardı. Önek ancak HTTP kurulum desteği
    // bırakıldığında eklenebilir.
    ayarlar.Cookie.Name = "Csrf";
    ayarlar.Cookie.SameSite = SameSiteMode.Strict;
    ayarlar.Cookie.SecurePolicy = vekilArkasinda
        ? CookieSecurePolicy.Always
        : CookieSecurePolicy.SameAsRequest;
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

    // Ters vekil arkasındaysa çerez her zaman Secure işaretlenir; değilse
    // isteğin kendisine bakılır (HTTP kurulumda Secure çerez hiç gönderilmez
    // ve giriş tamamen bozulurdu).
    ayarlar.Cookie.SecurePolicy = vekilArkasinda
        ? CookieSecurePolicy.Always
        : CookieSecurePolicy.SameAsRequest;
});
var app = builder.Build();

// Sürüm açılışta kayda geçer: destek sırasında "hangi sürüm çalışıyor"
// sorusu, müşteriye sormadan kayıtlardan cevaplanabilsin.
app.Services.GetRequiredService<ILoggerFactory>()
    .CreateLogger("Uygulama")
    .LogInformation("Restoran Yönetim Sistemi sürüm {Surum} başlatılıyor.",
        typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "bilinmiyor");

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

// Vekilin ilettiği başlıklar, diğer her şeyden ÖNCE işlenmeli: sonraki
// katmanlar isteğin şemasını ve istemci adresini doğru görsün.
if (vekilArkasinda)
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<RestoranAPI.Altyapi.HataYakalayici>();

// HTTPS yönlendirmesi mümkün olan en erken noktada olmalı: oturum çerezi
// işlendikten sonra yönlendirmek, çerezin bir kez HTTP üzerinden gidip
// gelmesine yol açar.
//
// Yalnızca yönlendirmenin anlamlı olduğu durumlarda devreye girer. Sade HTTP
// dinleyen bir konteynerde hedef port bilinmediği için zaten çalışamaz; böyle
// bir kurulumda her açılışta beklenen bir uyarı basılırdı ve beklenen bir
// uyarıyı sürekli görmek operatörü uyarıları görmezden gelmeye alıştırır.
//
// Vekil arkasında normal istekler için yönlendirme kendiliğinden devre dışı
// kalır: X-Forwarded-Proto sayesinde istek zaten https görünür.
//
// TEK İSTİSNA konteynerin sağlık kontrolü. O istek vekili atlayıp doğrudan
// http://localhost:8080/saglik adresine gider, dolayısıyla yönlendirme
// devreye girer ve hedef portu bulamadığı için açılışta bir kez
// "Failed to determine the https port for redirect" uyarısı basar.
// Zararsızdır: yönlendirme yapılamayınca istek olduğu gibi devam eder ve
// sağlık kontrolü 200 ile Healthy döner. Uyarının tamamen susması için
// yönlendirmenin uygulamadan kaldırılması gerekir; vekil HTTP'yi zaten
// kenarda HTTPS'e çeviriyor ve uygulama dışarıya doğrudan açık değil, ama
// bu bir güvenlik duruşu kararıdır ve bilerek verilmelidir.
if (vekilArkasinda || app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseDefaultFiles();

// Statik dosyalardan ÖNCE olmalı: UseStaticFiles eşleşen dosyayı sunup zinciri
// kısa devre yapar, sonrasına konsaydı sayfa yüklenirken token çerezi hiç
// kurulmazdı.
app.UseMiddleware<RestoranAPI.Altyapi.CsrfKorumasi>();

app.UseStaticFiles();
app.UseSession();
app.UseRateLimiter();

app.UseAuthorization();

// Sağlık ucu kasıtlı olarak oturum istemez: konteyner denetleyicisi ve izleme
// araçları buraya kimlik doğrulamadan erişebilmeli. Dışarıya ayrıntı sızdırmaz,
// yalnızca "Healthy" / "Unhealthy" döner.
app.MapHealthChecks("/saglik");

app.MapControllers();

app.Run();

