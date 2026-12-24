using BankLite.Api.Data;
using BankLite.Api.Dtos;
using BankLite.Api.Models;
using BankLite.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace BankLite.Api.Controllers;

public class AuthController : ApiController
{
    public const string CookieName = "__Host-banklite";

    private readonly BankLiteDbContext _db;
    private readonly AuthService _auth;
    private readonly PasswordService _passwords;
    private readonly JwtService _jwt;

    public AuthController(BankLiteDbContext db, AuthService auth, PasswordService passwords, JwtService jwt)
    {
        _db = db;
        _auth = auth;
        _passwords = passwords;
        _jwt = jwt;
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("register")]
    public async Task<ActionResult<UserResponse>> Register(RegisterRequest req)
    {
        var errors = _passwords.ValidateComplexity(req.Password).Errors;
        if (errors.Count > 0) return BadRequest(new { error = "Şifre yeterince güçlü değil.", details = errors });

        var user = await _auth.RegisterAsync(req.Username, req.Password, req.FullName);
        if (user is null) return BadRequest(new { error = "Bu kullanıcı adı alınmış." });

        SignIn(user);
        return Ok(ToResponse(user));
    }

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<ActionResult<UserResponse>> Login(LoginRequest req)
    {
        var (result, user) = await _auth.LoginAsync(req.Username, req.Password, req.Code);
        if (result == LoginResult.TwoFactorRequired)
            return Unauthorized(new { error = "Doğrulama uygulamanızdaki 6 haneli kodu girin.", code = TransferService.OtpRequiredCode });
        if (result != LoginResult.Success)
            return Unauthorized(new { error = $"Bilgiler hatalı. {AuthService.MaxFailedLogins} hatalı denemeden sonra hesap 15 dakika kilitlenir." });

        SignIn(user!);
        return Ok(ToResponse(user!));
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserResponse>> Me()
        => Ok(ToResponse(await _db.Users.AsNoTracking().FirstAsync(u => u.Id == UserId)));

    [HttpPut("me")]
    public async Task<ActionResult<UserResponse>> UpdateMe(UpdateProfileRequest req)
    {
        await _db.Users.Where(u => u.Id == UserId).ExecuteUpdateAsync(s => s.SetProperty(u => u.FullName, req.FullName.Trim()));
        return await Me();
    }

    /// <summary>Bu ve diğer tüm cihazlardaki oturumları kapatır.</summary>
    [HttpPost("logout")]
    public async Task<ActionResult> Logout()
    {
        await _auth.LogoutEverywhereAsync(UserId);
        Response.Cookies.Delete(CookieName, CookieOptions(null));
        return NoContent();
    }

    [EnableRateLimiting("auth")]
    [HttpPost("change-password")]
    public async Task<ActionResult> ChangePassword(ChangePasswordRequest req)
    {
        var errors = await _auth.ChangePasswordAsync(UserId, req.OldPassword, req.NewPassword);
        if (errors.Count > 0) return BadRequest(new { error = "Şifre değiştirilemedi.", details = errors });
        await RefreshSessionAsync();
        return NoContent();
    }

    [EnableRateLimiting("auth")]
    [HttpPost("2fa/setup")]
    public async Task<ActionResult> SetupTwoFactor(TwoFactorSetupRequest req)
    {
        if (!await _auth.CheckPasswordAsync(UserId, req.Password)) return BadRequest(new { error = "Şifre hatalı." });

        var secret = await _auth.BeginTwoFactorAsync(UserId);
        if (secret is null) return BadRequest(new { error = "İki adımlı doğrulama zaten açık." });

        var username = await _db.Users.Where(u => u.Id == UserId).Select(u => u.Username).FirstAsync();
        return Ok(new { secret, uri = TotpService.BuildUri(username, secret) });
    }

    [EnableRateLimiting("auth")]
    [HttpPost("2fa/enable")]
    public async Task<ActionResult> EnableTwoFactor(TwoFactorCodeRequest req)
    {
        if (!await _auth.SetTwoFactorAsync(UserId, true, req.Code)) return BadRequest(new { error = "Kod hatalı." });
        await RefreshSessionAsync();
        return NoContent();
    }

    [EnableRateLimiting("auth")]
    [HttpPost("2fa/disable")]
    public async Task<ActionResult> DisableTwoFactor(TwoFactorDisableRequest req)
    {
        if (!await _auth.CheckPasswordAsync(UserId, req.Password) || !await _auth.SetTwoFactorAsync(UserId, false, req.Code))
            return BadRequest(new { error = "Şifre veya kod hatalı." });
        await RefreshSessionAsync();
        return NoContent();
    }

    // Diğer oturumlar kapandıktan sonra bu cihaz yeni oturumla devam eder
    private async Task RefreshSessionAsync() => SignIn(await _db.Users.AsNoTracking().FirstAsync(u => u.Id == UserId));

    private void SignIn(User user)
    {
        var (token, expiresAt) = _jwt.CreateToken(user);
        Response.Cookies.Append(CookieName, token, CookieOptions(expiresAt));
    }

    // HttpOnly: sayfadaki JavaScript okuyamaz. __Host-: yalnızca HTTPS (ve localhost), alt alan adları ezemez.
    private static CookieOptions CookieOptions(DateTime? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        Expires = expiresAt
    };

    private static UserResponse ToResponse(User u) => new(u.Username, u.FullName, u.TwoFactorEnabled);
}
