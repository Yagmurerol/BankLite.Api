namespace BankLite.Api.Models
{
    public enum TransferStatus
    {
        Pending = 0,      // ✅ SECURITY (A04): Waiting for confirmation/OTP
        Completed = 1,    // ✅ SECURITY (A04): Confirmed and executed
        Failed = 2,       // ✅ SECURITY (A04): Rejected or expired
        Expired = 3       // ✅ SECURITY (A04): Timeout without confirmation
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

        // ✅ SECURITY (OWASP A04 - Insecure Design): 2-Phase Transfer State
        // Phase 1: Initiate → Status = Pending (no fund movement)
        // Phase 2: Confirm → Status = Completed (fund movement happens)
        // Timeout: If not confirmed within PendingExpiresAt → Status = Expired
        public TransferStatus Status { get; set; } = TransferStatus.Pending;
        public DateTime? PendingExpiresAt { get; set; } = null; // ✅ SECURITY: Timeout for pending transfers

        // OTP
        public bool OtpRequired { get; set; }
        public bool OtpVerified { get; set; }
        public string? OtpCode { get; set; }
        public DateTime? OtpExpiresAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? CompletedAt { get; set; }

        public Account? FromAccount { get; set; }
        public Receipt? Receipt { get; set; }
    }
}

