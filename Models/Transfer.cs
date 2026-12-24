namespace BankLite.Api.Models
{
    public enum TransferStatus
    {
        Pending = 0,    // Onay bekliyor, para hareket etmedi
        Completed = 1,
        Failed = 2,
        Expired = 3     // Süresinde onaylanmadı
    }

    public class Transfer
    {
        public int Id { get; set; }
        public int FromAccountId { get; set; }

        public string ToIban { get; set; } = default!;
        public decimal Amount { get; set; }
        public string? Description { get; set; }

        public string? IdempotencyKey { get; set; }
        public string? RequestHash { get; set; }

        public TransferStatus Status { get; set; } = TransferStatus.Pending;
        public DateTime? PendingExpiresAt { get; set; }

        public bool OtpRequired { get; set; }
        public bool OtpVerified { get; set; }
        public int OtpFailedAttempts { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; set; }

        public Account? FromAccount { get; set; }
        public Receipt? Receipt { get; set; }
    }
}
