using CryptoLab.Api;
using CryptoLab.Api.Filters;
using CryptoLab.Api.Options;
using CryptoLab.Common;
using CryptoLab.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    // кнопка Authorize у Swagger: сюди вставляють access token
    o.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    o.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ---- Лаб. 8: OpenID Connect (Keycloak) ----
var authority = builder.Configuration["Keycloak:Authority"]!;   // http://localhost:8080/realms/oidc-lab
var audience = builder.Configuration["Keycloak:Audience"]!;     // lab-api

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.Authority = authority;                 // звідси береться OIDC discovery і ключі підпису (JWKS)
        o.RequireHttpsMetadata = false;          // локальний Keycloak працює по http
        o.MapInboundClaims = false;              // лишаємо імена claim як у токені (sub, aud ...)
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,     // підпис перевіряється ключами realm
            ValidateIssuer = true,
            ValidIssuer = authority,             // iss має бути http://localhost:8080/realms/oidc-lab
            ValidateAudience = true,
            ValidAudience = audience,            // aud має містити lab-api (у ID token aud = lab-spa -> 401)
            ValidateLifetime = true,             // exp / nbf
            ClockSkew = TimeSpan.FromSeconds(5)
        };
    });

// єдина політика для ВСІХ маршрутів: потрібен автентифікований користувач
builder.Services.AddAuthorization(o =>
{
    o.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
        .RequireAuthenticatedUser()
        .Build();
});

// CORS: SPA на іншому origin (http://localhost:4200)
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? new[] { "http://localhost:4200" };
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origins)
    .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
    .WithHeaders("Authorization", "Content-Type", "x-session-id", "x-rsa-id")
    .WithExposedHeaders("x-rsa-id")));            // щоб браузер дозволив JS прочитати цей заголовок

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

app.UseRouting();
app.UseCors();             // ПЕРЕД автентифікацією: preflight OPTIONS відповідає CORS, без токена
app.UseAuthentication();   // читає й перевіряє Bearer-токен
app.UseAuthorization();    // застосовує FallbackPolicy: без валідного токена -> 401

app.MapControllers();   // підключає всі контролери з папки Controllers

app.Run();