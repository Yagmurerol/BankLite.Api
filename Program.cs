using BankLite.Api.Data;
using BankLite.Api.Middleware;
using BankLite.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// ================== SERVICES ==================

// ✅ SECURITY: Enable automatic model validation
builder.Services.AddControllers(options =>
{
    // Suppress automatic 400 response to allow custom error handling
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = false;
});

// Add exception handler
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();


// DB
builder.Services.AddDbContext<BankLiteDbContext>(opt =>
{
    opt.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
});

// Services
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<AlertService>();
builder.Services.AddScoped<BeneficiaryService>();
builder.Services.AddScoped<IbanService>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<PasswordService>();
builder.Services.AddScoped<ReceiptService>();
builder.Services.AddScoped<RedirectService>();
builder.Services.AddScoped<TermDepositService>();
builder.Services.AddScoped<TransferService>();
builder.Services.AddScoped<TwoFactorService>();

// JWT Auth
var jwtKey = builder.Configuration["Jwt:Key"];

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.IncludeErrorDetails = true;
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = !builder.Environment.IsDevelopment(),
            ValidateAudience = !builder.Environment.IsDevelopment(),
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.Zero,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey!)
            )
        };

        opt.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("JwtAuth");
                logger.LogError(context.Exception, "❌ JWT authentication failed: {Message}", context.Exception?.Message);
                logger.LogError("Token validation details - Exception type: {ExceptionType}", context.Exception?.GetType().Name);
                return Task.CompletedTask;
            },
            OnMessageReceived = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("JwtAuth");
                var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();
                logger.LogWarning("JWT header present: {Present}, length: {Length}",
                    !string.IsNullOrWhiteSpace(authHeader),
                    authHeader?.Length ?? 0);
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("JwtAuth");
                logger.LogWarning("JWT challenge: {Error} {Description}", context.Error, context.ErrorDescription);
                return Task.CompletedTask;
            },
            OnTokenValidated = context =>
            {
                if (context.SecurityToken is not JwtSecurityToken jwt ||
                    !string.Equals(jwt.Header.Alg, SecurityAlgorithms.HmacSha256, StringComparison.Ordinal))
                {
                    context.Fail("Invalid token algorithm");
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{

    options.AddPolicy("AdminOnly", policy =>
        policy.RequireRole("Admin"));
});

// Swagger + JWT
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "BankLite API",
        Version = "v1"
    });


    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT token gir: Bearer {token}"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] {}
        }
    });
});

// ✅ SECURITY: Strict CORS policy - environment/config driven allowlist
builder.Services.AddCors(options =>
{
    options.AddPolicy("Secure", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
        if (origins.Length > 0)
        {
            policy.WithOrigins(origins)
                  .AllowAnyHeader()
                  .AllowAnyMethod();

            if (builder.Configuration.GetValue<bool>("Cors:AllowCredentials"))
            {
                policy.AllowCredentials();
            }
        }
        else
        {
            // No allowed origins configured: deny all cross-origin requests
            policy.DisallowCredentials();
        }
    });
});

  

var app = builder.Build();

// ================== PIPELINE ==================

// Exception handling middleware
app.UseExceptionHandler();

// ✅ SECURITY: Use strict CORS policy
app.UseCors("Secure");

// ✅ SECURITY: Only expose Swagger in Development (BEFORE authentication!)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "BankLite API v1");
        c.RoutePrefix = ""; // Swagger at root /
    });
}

// ✅ SECURITY: Skip HTTPS redirection in Development
// Güvenlik başlıkları geliştirmede kapalı: CSP, Swagger arayüzünü engelliyor.
if (!app.Environment.IsDevelopment())
{
    app.UseMiddleware<SecurityHeadersMiddleware>();
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();

// Giriş, kayıt ve transfer uçlarında deneme sınırı (kimlik doğrulamadan sonra: kullanıcı başına sayar)
app.UseMiddleware<RateLimitingMiddleware>();

app.MapControllers();

app.Run();
