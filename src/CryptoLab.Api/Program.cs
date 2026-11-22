using CryptoLab.Api;
using CryptoLab.Api.Filters;
using CryptoLab.Api.Options;
using CryptoLab.Common;
using CryptoLab.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IRsaService, RsaService>();
builder.Services.AddSingleton<IAesService, AesService>();
builder.Services.AddSingleton<IHashService, HashService>();
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<KeyStorage>();
builder.Services.AddSingleton<SessionStorage>();
builder.Services.AddScoped<SessionValidationFilter>();
builder.Services.Configure<SessionSettings>(builder.Configuration.GetSection("Session"));

var app = builder.Build();

// При старті генеруємо 10 пар RSA ключів
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.RsaKeys.Any())
    {
        var rsaService = scope.ServiceProvider.GetRequiredService<IRsaService>();
        var keyStorage = scope.ServiceProvider.GetRequiredService<KeyStorage>();
        for (var i = 0; i < 10; i++)
            keyStorage.Add(rsaService.GenerateCryptoKeys());
    }
}

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();   // підключає всі контролери з папки Controllers

app.Run();