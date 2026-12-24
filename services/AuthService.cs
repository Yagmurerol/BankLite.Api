using BankLite.Api.Data;
using BankLite.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BankLite.Api.Services
{
    public enum LoginResult { Success, Invalid, TwoFactorRequired }

    public class AuthService
    {
        public const int MaxFailedLogins = 5;
        public static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);

        // Kullanıcı yokken de aynı süre harcansın diye doğrulanan hash
        private static readonly Lazy<string> DummyHash =
            new(() => BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString(), 12));

        private readonly BankLiteDbContext _db;
        private readonly PasswordService _passwords;
        private readonly TotpService _totp;
        private readonly AlertService _alerts;
        private readonly ILogger<AuthService> _logger;

        public AuthService(BankLiteDbContext db, PasswordService passwords, TotpService totp, AlertService alerts, ILogger<AuthService> logger)
        {
            _db = db;
            _passwords = passwords;
            _totp = totp;
            _alerts = alerts;
            _logger = logger;
        }

        public async Task<User?> RegisterAsync(string username, string password, string fullName)
        {
            if (await _db.Users.AnyAsync(u => u.Username == username)) return null;

            var hash = _passwords.Hash(password);
            var user = new User
            {
                Username = username,
                FullName = fullName.Trim(),
                PasswordHash = hash,
                PasswordHistory = hash,
                Role = "Customer"
            };
            _db.Users.Add(user);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException) // aynı anda aynı kullanıcı adıyla kayıt
            {
                return null;
            }
            _logger.LogInformation("Yeni kullanıcı {UserId}", user.Id);
            return user;
        }

        public async Task<(LoginResult Result, User? User)> LoginAsync(string username, string password, string? code)
        {
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Username == username);
            var passwordValid = _passwords.Verify(password, user?.PasswordHash ?? DummyHash.Value);
            if (user is null) return (LoginResult.Invalid, null);

            var now = DateTime.UtcNow;
            // Kilit ayrı bir mesajla bildirilmez; hesabın varlığını ele verirdi.
            if (user.LockoutUntil > now)
            {
                _logger.LogWarning("Kilitli hesaba giriş denemesi {UserId}", user.Id);
                return (LoginResult.Invalid, null);
            }

            if (!passwordValid)
            {
                await RecordFailureAsync(user.Id, now);
                return (LoginResult.Invalid, null);
            }

            if (user.TwoFactorEnabled)
            {
                if (string.IsNullOrEmpty(code)) return (LoginResult.TwoFactorRequired, null);
                if (!await VerifyTotpAsync(user.Id, code))
                {
                    await RecordFailureAsync(user.Id, now);
                    return (LoginResult.Invalid, null);
                }
            }

            var newHash = _passwords.ShouldUpgradeHash(user.PasswordHash) ? _passwords.Hash(password) : user.PasswordHash;
            await _db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s
                .SetProperty(u => u.FailedLoginAttempts, 0)
                .SetProperty(u => u.LockoutUntil, (DateTime?)null)
                .SetProperty(u => u.LastLoginAt, now)
                .SetProperty(u => u.PasswordHash, newHash));
            _logger.LogInformation("Başarılı giriş {UserId}", user.Id);
            return (LoginResult.Success, user);
        }

        /// <summary>Kodu doğrular ve tek kullanımlık yapar: aynı anda gelen iki istekten yalnızca biri geçer.</summary>
        public async Task<bool> VerifyTotpAsync(int userId, string? code)
        {
            var user = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
            if (user.TotpSecretProtected is null) return false;

            var step = _totp.Verify(_totp.Unprotect(user.TotpSecretProtected), code, user.LastTotpStep, DateTimeOffset.UtcNow);
            if (step is null) return false;

            return await _db.Users
                .Where(u => u.Id == userId && u.LastTotpStep < step)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastTotpStep, step.Value)) == 1;
        }

        public async Task<bool> CheckPasswordAsync(int userId, string password)
        {
            var user = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
            var now = DateTime.UtcNow;
            if (user.LockoutUntil > now) return false;
            if (_passwords.Verify(password, user.PasswordHash)) return true;
            await RecordFailureAsync(userId, now);
            return false;
        }

        /// <returns>Hata listesi; boşsa şifre değişmiştir ve diğer tüm oturumlar kapanmıştır.</returns>
        public async Task<IReadOnlyList<string>> ChangePasswordAsync(int userId, string oldPassword, string newPassword)
        {
            if (!await CheckPasswordAsync(userId, oldPassword)) return new[] { "Mevcut şifre hatalı." };

            var errors = _passwords.ValidateComplexity(newPassword).Errors;
            if (errors.Count > 0) return errors;

            var user = await _db.Users.FirstAsync(u => u.Id == userId);
            if (_passwords.Verify(newPassword, user.PasswordHash) || _passwords.HasBeenUsedBefore(newPassword, user.PasswordHistory))
                return new[] { "Son 5 şifrenizden birini kullanamazsınız." };

            user.PasswordHash = _passwords.Hash(newPassword);
            user.PasswordHistory = _passwords.AddToHistory(user.PasswordHash, user.PasswordHistory);
            user.SessionVersion++;
            await _db.SaveChangesAsync();
            await _alerts.CreateAlertAsync(userId, AlertType.Security, "Şifre değiştirildi", "Bu işlemi siz yapmadıysanız hemen bankayla görüşün.");
            return Array.Empty<string>();
        }

        public Task LogoutEverywhereAsync(int userId)
            => _db.Users.Where(u => u.Id == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.SessionVersion, u => u.SessionVersion + 1));

        /// <summary>Yeni gizli anahtar üretir. Kullanıcı bir kodla onaylayana kadar etkinleşmez.</summary>
        public async Task<string?> BeginTwoFactorAsync(int userId)
        {
            var secret = _totp.CreateSecret();
            var updated = await _db.Users.Where(u => u.Id == userId && !u.TwoFactorEnabled)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.TotpSecretProtected, _totp.Protect(secret))
                    .SetProperty(u => u.LastTotpStep, 0L));
            return updated == 1 ? TotpService.ToBase32(secret) : null;
        }

        public async Task<bool> SetTwoFactorAsync(int userId, bool enabled, string code)
        {
            if (!await VerifyTotpAsync(userId, code)) return false;

            await _db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(s => s
                .SetProperty(u => u.TwoFactorEnabled, enabled)
                .SetProperty(u => u.TotpSecretProtected, u => enabled ? u.TotpSecretProtected : null)
                .SetProperty(u => u.SessionVersion, u => u.SessionVersion + 1));
            await _alerts.CreateAlertAsync(userId, AlertType.Security,
                enabled ? "İki adımlı doğrulama açıldı" : "İki adımlı doğrulama kapatıldı",
                "Bu işlemi siz yapmadıysanız hemen bankayla görüşün.");
            return true;
        }

        private async Task RecordFailureAsync(int userId, DateTime now)
        {
            await _db.Users.Where(u => u.Id == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.FailedLoginAttempts, u => u.FailedLoginAttempts + 1));

            var locked = await _db.Users.Where(u => u.Id == userId && u.FailedLoginAttempts >= MaxFailedLogins)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.LockoutUntil, now.Add(LockoutTime))
                    .SetProperty(u => u.FailedLoginAttempts, 0));
            if (locked == 1)
            {
                _logger.LogWarning("Hesap kilitlendi {UserId}", userId);
                await _alerts.CreateAlertAsync(userId, AlertType.Security, "Hesabınız geçici olarak kilitlendi",
                    "Çok sayıda hatalı giriş denemesi yapıldı. Siz değilseniz şifrenizi değiştirin.");
            }
        }
    }
}
