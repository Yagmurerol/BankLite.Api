namespace BankLite.Api.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = default!;
        public string PasswordHash { get; set; } = default!;
        public string FullName { get; set; } = default!;
        public string Role { get; set; } = "Customer";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Son 5 şifrenin hash'i, virgülle ayrılmış
        public string PasswordHistory { get; set; } = "";

        // Hesap kilidi
        public int FailedLoginAttempts { get; set; }
        public DateTime? LockoutUntil { get; set; }
        public DateTime? LastLoginAt { get; set; }

        // Artınca eski oturumların tamamı geçersiz olur
        public int SessionVersion { get; set; }

        // Doğrulama uygulaması (TOTP). Gizli anahtar şifrelenmiş saklanır.
        public bool TwoFactorEnabled { get; set; }
        public string? TotpSecretProtected { get; set; }

        // Son kullanılan kodun zaman adımı; aynı kod ikinci kez geçmez
        public long LastTotpStep { get; set; }

        public List<Account> Accounts { get; set; } = new();
        public List<Beneficiary> Beneficiaries { get; set; } = new();
    }
}
