using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using BankLite.Api.Controllers;
using BankLite.Api.Data;
using BankLite.Api.Middleware;
using BankLite.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = 64 * 1024;
});

builder.Services.AddControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddDbContext<BankLiteDbContext>(o => o.UseSqlServer(cfg.GetConnectionString("Default")));

// TOTP anahtarlarını şifreler. Birden çok sunucuda ortak bir anahtar klasörü gerekir.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("BankLite");
if (cfg["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

builder.Services.AddSingleton<IbanService>();
builder.Services.AddSingleton<PasswordService>();
builder.Services.AddSingleton<TotpService>();
builder.Services.AddSingleton<JwtService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<AlertService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<BeneficiaryService>();
builder.Services.AddScoped<ReceiptService>();
builder.Services.AddScoped<TermDepositService>();
builder.Services.AddScoped<TransferService>();

// Anahtar repoda tutulmaz. Geliştirmede tanımlı değilse her açılışta rastgele üretilir (oturumlar yenilenir).
var jwtKey = cfg["Jwt:Key"];
if (string.IsNullOrEmpty(jwtKey) && builder.Environment.IsDevelopment())
    jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
if (jwtKey is null || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:Key tanımlı değil veya 32 bayttan kısa. README'deki Yayına alma bölümüne bakın.");

var jwt = new JwtSettings(
    new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
    cfg["Jwt:Issuer"] ?? "BankLite",
    cfg["Jwt:Audience"] ?? "BankLiteClient",
    cfg.GetValue("Jwt:ExpiresMinutes", 15));
builder.Services.AddSingleton(jwt);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = jwt.Key,
        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
        ClockSkew = TimeSpan.Zero,
        RoleClaimType = ClaimTypes.Role
    };
    o.Events = new JwtBearerEvents
    {
        // Oturum yalnızca HttpOnly çerezden okunur
        OnMessageReceived = ctx =>
        {
            ctx.Token = ctx.Request.Cookies[AuthController.CookieName];
            if (string.IsNullOrEmpty(ctx.Token)) ctx.NoResult();
            return Task.CompletedTask;
        },
        // Şifre değişince, 2FA açılıp kapanınca veya çıkışta sürüm artar; eski oturumlar reddedilir
        OnTokenValidated = async ctx =>
        {
            var db = ctx.HttpContext.RequestServices.GetRequiredService<BankLiteDbContext>();
            var ok = int.TryParse(ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                     && int.TryParse(ctx.Principal.FindFirstValue(JwtService.SessionVersionClaim), out var version)
                     && await db.Users.AnyAsync(u => u.Id == id && u.SessionVersion == version);
            if (!ok) ctx.Fail("Oturum geçersiz.");
        }
    };
});

// [AllowAnonymous] yazılmayan her uç oturum ister; unutulan bir uç açıkta kalmaz
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = async (ctx, ct) =>
        await ctx.HttpContext.Response.WriteAsJsonAsync(new { error = "Çok fazla istek. Bir dakika sonra tekrar deneyin." }, ct);

    static string Ip(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor";
    static RateLimitPartition<string> PerMinute(string key, int limit) => RateLimitPartition.GetSlidingWindowLimiter(key,
        _ => new SlidingWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6 });

    var auth = cfg.GetValue("RateLimits:AuthPerMinute", 10);
    var money = cfg.GetValue("RateLimits:MoneyPerMinute", 20);
    var general = cfg.GetValue("RateLimits:GeneralPerMinute", 300);
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c => PerMinute(Ip(c), general));
    o.AddPolicy("auth", c => PerMinute("auth:" + Ip(c), auth));
    o.AddPolicy("money", c => PerMinute("money:" + (c.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Ip(c)), money));
});

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(cfg.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>())
    .WithMethods("GET", "POST", "PUT", "DELETE")
    .WithHeaders("Content-Type", "X-Idempotency-Key")
    .AllowCredentials()));

builder.Services.AddHsts(o =>
{
    o.MaxAge = TimeSpan.FromDays(365);
    o.IncludeSubDomains = true;
});
builder.Services.AddSwaggerGen(c => c.SchemaFilter<SwaggerPasswordMaskFilter>());

var app = builder.Build();

app.UseExceptionHandler();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseMiddleware<CookieOriginMiddleware>();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

app.Run();

// Testlerin uygulamayı başlatabilmesi için
public partial class Program { }
