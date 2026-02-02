using System.Security.Cryptography;
using System.Text;

namespace BankLite.Api.Services
{
    public class TwoFactorService
    {
        private readonly IConfiguration _cfg;
        private readonly Random _rng = new();
        private readonly string _secret;

        public TwoFactorService(IConfiguration cfg)
        {
            _cfg = cfg;
            _secret = _cfg["TwoFactor:Secret"] ?? "dev-only-change-this";
        }

        public bool IsEnabled() => bool.TryParse(_cfg["TwoFactor:Enabled"], out var b) && b;

        public bool ShouldRequireOtp(decimal amount)
        {
            var threshold = decimal.TryParse(_cfg["TwoFactor:AmountThreshold"], out var t) ? t : 5000m;
            return IsEnabled() && amount >= threshold;
        }

        public (string code, DateTime expiresAt) CreateOtp()
        {
            var len = int.TryParse(_cfg["TwoFactor:OtpLength"], out var l) ? l : 6;
            var ttl = int.TryParse(_cfg["TwoFactor:OtpTtlMinutes"], out var m) ? m : 5;

            var min = (int)Math.Pow(10, len - 1);
            var max = (int)Math.Pow(10, len) - 1;
            var code = _rng.Next(min, max).ToString();

            return (code, DateTime.UtcNow.AddMinutes(ttl));
        }

        public string HashOtp(string code)
        {
            var input = (code ?? string.Empty).Trim();
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_secret));
            var bytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(bytes);
        }

        public bool Verify(string input, string storedHash, DateTime? exp)
        {
            if (exp is null || exp < DateTime.UtcNow) return false;
            if (string.IsNullOrWhiteSpace(storedHash)) return false;
            var computed = HashOtp(input ?? "");
            return computed.Equals(storedHash, StringComparison.OrdinalIgnoreCase);
        }
    }
}
