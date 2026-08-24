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
builder.Services.AddSession(ayarlar =>
{
    ayarlar.IdleTimeout = TimeSpan.FromHours(8);
    ayarlar.Cookie.HttpOnly = true;
    ayarlar.Cookie.IsEssential = true;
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

app.UseSwagger();
app.UseSwaggerUI();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.UseMiddleware<RestoranAPI.Altyapi.HataYakalayici>();
app.UseSession();
app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();

app.Run();

