using System.Security.Cryptography;
using System.Text;

namespace BankLite.Api.Services
{
    /// <summary>
    /// ✅ SECURITY: Password hashing and validation service
    /// - BCrypt with configurable work factor
    /// - Legacy SHA256 support with automatic upgrade
    /// - Password complexity validation (min 10 chars, uppercase, lowercase, numbers, special chars)
    /// - Common password blacklist checking
    /// - Password history to prevent reuse
    /// </summary>
    public class PasswordService
    {
        private readonly int _workFactor;

        public PasswordService(IConfiguration cfg)
        {
            _workFactor = int.TryParse(cfg["Security:BCryptWorkFactor"], out var wf) ? wf : 12;
        }

        /// <summary>
        /// Validates password complexity and returns detailed errors if invalid
        /// </summary>
        public PasswordValidator.ValidationResult ValidateComplexity(string password)
        {
            return PasswordValidator.Validate(password);
        }

        /// <summary>
        /// Checks if password has been used before (prevents reuse of last 5 passwords)
        /// </summary>
        public bool HasBeenUsedBefore(string password, string passwordHistory)
        {
            if (string.IsNullOrWhiteSpace(passwordHistory))
                return false;

            var previousHashes = passwordHistory.Split(',', StringSplitOptions.RemoveEmptyEntries);
            
            // Check against last 5 passwords
            foreach (var hash in previousHashes.Take(5))
            {
                if (Verify(password, hash.Trim()))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Adds current password to history (keeps last 5)
        /// </summary>
        public string AddToHistory(string newHash, string currentHistory)
        {
            var history = new List<string> { newHash };

            if (!string.IsNullOrWhiteSpace(currentHistory))
            {
                var previous = currentHistory.Split(',', StringSplitOptions.RemoveEmptyEntries);
                history.AddRange(previous.Take(4)); // Keep last 4 in addition to new one
            }

            return string.Join(",", history);
        }

        public string Hash(string password)
        {
            return BCrypt.Net.BCrypt.HashPassword(password, _workFactor);
        }

        public bool Verify(string password, string hash)
        {
            if (string.IsNullOrWhiteSpace(hash)) return false;

            if (IsLegacySha256(hash))
            {
                return HashLegacySha256(password).Equals(hash, StringComparison.OrdinalIgnoreCase);
            }

            return BCrypt.Net.BCrypt.Verify(password, hash);
        }

        public bool ShouldUpgradeHash(string hash)
        {
            if (string.IsNullOrWhiteSpace(hash)) return false;
            if (IsLegacySha256(hash)) return true;

            try
            {
                return BCrypt.Net.BCrypt.PasswordNeedsRehash(hash, _workFactor);
            }
            catch
            {
                return true;
            }
        }

        private static bool IsLegacySha256(string hash)
        {
            if (hash.Length != 64) return false;
            foreach (var c in hash)
            {
                var isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex) return false;
            }
            return true;
        }

        private static string HashLegacySha256(string password)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
            return Convert.ToHexString(bytes);
        }
    }
}
