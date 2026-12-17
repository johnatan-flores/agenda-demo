using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Agenda.Api.Data;
using Agenda.Api.Endpoints;
using Agenda.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// O Render informa a porta pela variável PORT; localmente vale o ASPNETCORE_URLS.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } porta)
    builder.WebHost.UseUrls($"http://0.0.0.0:{porta}");

// Segredos vêm só de variáveis de ambiente (ou do Key Vault em produção). Nada fica no código.
var conexao = Conexao.Montar(cfg["DATABASE_URL"] ?? cfg.GetConnectionString("Agenda"))
              ?? throw new InvalidOperationException("Defina DATABASE_URL (string de conexão do PostgreSQL).");
var jwtKey = cfg["JWT_KEY"];
if (string.IsNullOrEmpty(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException("Defina JWT_KEY com pelo menos 32 caracteres.");
if (string.IsNullOrEmpty(cfg["ADMIN_EMAIL"]) || string.IsNullOrEmpty(cfg["ADMIN_SENHA"]))
    throw new InvalidOperationException("Defina ADMIN_EMAIL e ADMIN_SENHA.");

builder.Services.AddDbContext<AgendaDb>(o => o.UseNpgsql(conexao));
builder.Services.AddSingleton<Relogio>();
builder.Services.AddScoped<Horarios>();
builder.Services.AddScoped<DemoSeeder>();
builder.Services.AddHostedService<DemoResetService>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownNetworks.Clear(); o.KnownProxies.Clear(); // Render fica na frente como proxy
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = "agenda-demo", ValidAudience = "agenda-demo",
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromMinutes(1),
    };
});
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    string Ip(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "anon";
    o.AddPolicy("publico", c => RateLimitPartition.GetFixedWindowLimiter(Ip(c),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(10) }));
    o.AddPolicy("login", c => RateLimitPartition.GetFixedWindowLimiter(Ip(c),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5) }));
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<DemoSeeder>().GarantirAsync();

app.UseForwardedHeaders();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["X-Robots-Tag"] = "noindex"; // demonstração: fora do Google
    await next();
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

Publico.Mapear(app);
Admin.Mapear(app, cfg);

// Rotas do Angular (/, /painel, /painel/login) caem no index.html.
app.MapFallbackToFile("index.html");

app.Run();

static class Conexao
{
    /// <summary>Aceita tanto "Host=...;Username=..." quanto a URL postgres:// que a Neon e o Render fornecem.</summary>
    public static string? Montar(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return null;
        valor = valor.Trim().Trim('"', '\'').Trim(); // aceita colado com aspas por engano
        if (!valor.StartsWith("postgres")) return valor;
        var uri = new Uri(valor);
        var userInfo = uri.UserInfo.Split(':', 2);
        var b = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = uri.Host, Port = uri.Port > 0 ? uri.Port : 5432, Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
        };
        var q = System.Web.HttpUtility.ParseQueryString(uri.Query);
        b.SslMode = (q["sslmode"] ?? "prefer") switch
        {
            "require" => Npgsql.SslMode.Require, "verify-full" => Npgsql.SslMode.VerifyFull,
            "disable" => Npgsql.SslMode.Disable, _ => Npgsql.SslMode.Prefer,
        };
        return b.ConnectionString;
    }
}
