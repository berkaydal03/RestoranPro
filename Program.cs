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
builder.Services.AddSwaggerGen();
var app = builder.Build();
app.UseSwagger();
app.UseSwaggerUI();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();

app.Run();

