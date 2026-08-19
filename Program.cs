using RestoranAPI.Depolar;
using RestoranAPI.Servisler;


var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddSingleton<MasaAtamaBotu>();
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
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(ayarlar =>
{
    ayarlar.IdleTimeout = TimeSpan.FromHours(8);
    ayarlar.Cookie.HttpOnly = true;
    ayarlar.Cookie.IsEssential = true;
});
var app = builder.Build();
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

