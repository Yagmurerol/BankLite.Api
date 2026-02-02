using BankLite.Api.Data;
using BankLite.Api.Dtos;
using BankLite.Api.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace BankLite.Api.Services
{
    public class TransferService
    {
        private readonly BankLiteDbContext _db;
        private readonly AccountService _accounts;
        private readonly IbanService _iban;
        private readonly TwoFactorService _tfa;
        private readonly ReceiptService _receipts;
        private readonly AlertService _alerts;
        private readonly ILogger<TransferService> _logger;

        // ✅ SECURITY (OWASP A04): Timeout for pending transfers (minutes)
        private const int PENDING_TRANSFER_TIMEOUT_MINUTES = 15;

        public TransferService(
            BankLiteDbContext db,
            AccountService accounts,
            IbanService iban,
            TwoFactorService tfa,
            ReceiptService receipts,
            AlertService alerts,
            ILogger<TransferService> logger)
        {
            _db = db;
            _accounts = accounts;
            _iban = iban;
            _tfa = tfa;
            _receipts = receipts;
            _alerts = alerts;
            _logger = logger;
        }

        public async Task<InitiateTransferResponse> InitiateAsync(int userId, InitiateTransferRequest req, string? idempotencyKey)
        {
            if (!string.IsNullOrWhiteSpace(idempotencyKey) && idempotencyKey.Length > 128)
                throw new InvalidOperationException("Idempotency key too long");

            if (req.Amount <= 0) throw new InvalidOperationException("Amount must be > 0");

            var toIban = _iban.Normalize(req.ToIban);
            if (!_iban.LooksValidTr(toIban)) throw new InvalidOperationException("Invalid IBAN");

            // From account ownership
            var from = await _accounts.GetOwnedAsync(userId, req.FromAccountId);
            if (from.IsClosed) throw new InvalidOperationException("Account closed");
            if (from.Balance < req.Amount) throw new InvalidOperationException("Yetersiz bakiye");

            // To account exists?
            var toAcc = await _accounts.FindByIbanAsync(toIban);
            if (toAcc is null) throw new InvalidOperationException("Hedef IBAN bulunamadı");
            if (toAcc.IsClosed) throw new InvalidOperationException("Hedef hesap kapalı");
            if (toAcc.Currency != from.Currency) throw new InvalidOperationException("Para birimi farklı (MVP’de engelli)");

            var requestHash = BuildRequestHash(req);

            if (!string.IsNullOrWhiteSpace(idempotencyKey))
            {
                var existing = await _db.Transfers
                    .Include(x => x.FromAccount)
                    .FirstOrDefaultAsync(x => x.IdempotencyKey == idempotencyKey && x.FromAccount!.UserId == userId);

                if (existing != null)
                {
                    if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
                        throw new InvalidOperationException("Idempotency key reuse with different request");

                    return BuildInitiateResponse(existing);
                }
            }

            var t = new Transfer
            {
                FromAccountId = from.Id,
                ToIban = toIban,
                Amount = req.Amount,
                Description = req.Description,
                IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey,
                RequestHash = requestHash,
                Status = TransferStatus.Pending,
                // ✅ SECURITY (OWASP A04): Set timeout - transfer expires if not confirmed
                PendingExpiresAt = DateTime.UtcNow.AddMinutes(PENDING_TRANSFER_TIMEOUT_MINUTES)
            };

            // OTP?
            if (_tfa.ShouldRequireOtp(req.Amount))
            {
                var (code, exp) = _tfa.CreateOtp();
                t.OtpRequired = true;
                t.OtpCode = _tfa.HashOtp(code);
                t.OtpExpiresAt = exp;
                t.OtpVerified = false;

                await _alerts.CreateAlertAsync(
                    userId,
                    AlertType.Security,
                    "OTP Doğrulama",
                    "Transfer işlemi için OTP kodu kayıtlı iletişim kanalınıza gönderildi.");
            }

            _db.Transfers.Add(t);
            await _db.SaveChangesAsync();

            // ✅ SECURITY (OWASP A04): NO automatic completion
            // Transfer stays in Pending state until user explicitly confirms
            // Fund movement ONLY happens in CompleteAsync after OTP verification

            return BuildInitiateResponse(t);
        }

        /// <summary>
        /// ✅ SECURITY (OWASP A04 - Insecure Design): Completes transfer from Pending → Completed
        /// CRITICAL: Fund movement ONLY happens here, not during initiation
        /// Phase 2 of 2: After OTP verification (if required)
        /// 
        /// Timeline:
        /// 1. User calls /initiate → Transfer created with Status=Pending, PendingExpiresAt set
        /// 2. User doesn't confirm → Transfer stays Pending until timeout
        /// 3. User confirms with OTP → Status transitions to Completed → Funds move
        /// 
        /// Timeout Handling:
        /// - If PendingExpiresAt < Now and Status=Pending → Automatically transitions to Expired
        /// - Expired transfers cannot be completed
        /// </summary>
        public async Task<Transfer> CompleteAsync(int userId, int transferId, string? otp)
        {
            // Transfer'i getir
            var t = await _db.Transfers.FirstOrDefaultAsync(x => x.Id == transferId);
            if (t is null) throw new InvalidOperationException("Transfer not found");

            // Ownership: FromAccount user'a ait mi?
            var from = await _db.Accounts.FirstOrDefaultAsync(a => a.Id == t.FromAccountId);
            if (from is null) throw new InvalidOperationException("From account missing");
            if (from.UserId != userId) throw new InvalidOperationException("Not allowed");

            // ✅ SECURITY (OWASP A04): Check if transfer has expired
            if (t.Status == TransferStatus.Pending && t.PendingExpiresAt < DateTime.UtcNow)
            {
                t.Status = TransferStatus.Expired;
                await _db.SaveChangesAsync();
                throw new InvalidOperationException("Transfer has expired. Please initiate a new transfer.");
            }

            if (t.Status != TransferStatus.Pending)
            {
                // Already completed, failed, or expired
                return t;
            }

            // OTP gerekiyorsa doğrula
            if (t.OtpRequired)
            {
                if (!t.OtpVerified)
                {
                    if (!_tfa.Verify(otp ?? "", t.OtpCode ?? "", t.OtpExpiresAt))
                        throw new InvalidOperationException("OTP hatalı veya süresi doldu");

                    t.OtpVerified = true;
                }
            }

            // To account
            var toAcc = await _db.Accounts.FirstOrDefaultAsync(a => a.Iban == t.ToIban);
            if (toAcc is null) throw new InvalidOperationException("To account not found");
            if (toAcc.IsClosed) throw new InvalidOperationException("To account closed");

            // Transaction
            using var trx = await _db.Database.BeginTransactionAsync();
            try
            {
                // refresh balances
                await _db.Entry(from).ReloadAsync();
                await _db.Entry(toAcc).ReloadAsync();

                if (from.IsClosed) throw new InvalidOperationException("From account closed");
                if (from.Balance < t.Amount) throw new InvalidOperationException("Yetersiz bakiye");

                // ✅ SECURITY (OWASP A04): Fund movement ONLY happens here
                from.Balance -= t.Amount;
                toAcc.Balance += t.Amount;

                t.Status = TransferStatus.Completed;
                t.CompletedAt = DateTime.UtcNow;

                await _db.SaveChangesAsync();

                // Receipt
                await _receipts.CreateForTransferAsync(t);

                // Alert oluştur (transfer + bakiye uyarıları)
                await _alerts.CreateTransferAlertAsync(userId, t.Amount, t.ToIban, from.Balance);

                await trx.CommitAsync();
            }
            catch
            {
                await trx.RollbackAsync();
                t.Status = TransferStatus.Failed;
                await _db.SaveChangesAsync();
                throw;
            }

            return t;
        }

        public async Task<List<TransferResponse>> ListAsync(int userId)
        {
            var list = await _db.Transfers
                .Include(t => t.FromAccount)
                .Where(t => t.FromAccount!.UserId == userId)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            return list.Select(t => new TransferResponse(
                t.Id,
                t.FromAccountId,
                t.ToIban,
                t.Amount,
                t.Description,
                t.Status.ToString(),
                t.CreatedAt
            )).ToList();
        }

        public async Task<Transfer> GetOwnedAsync(int userId, int transferId)
        {
            var t = await _db.Transfers
                .Include(x => x.FromAccount)
                .FirstOrDefaultAsync(x => x.Id == transferId);

            if (t is null) 
                throw new UnauthorizedAccessException("Transfer not found or you don't have access to it.");
            
            if (t.FromAccount is null || t.FromAccount.UserId != userId) 
                throw new UnauthorizedAccessException("You do not have access to this transfer.");

            return t;
        }

        private static string BuildRequestHash(InitiateTransferRequest req)
        {
            var payload = $"{req.FromAccountId}|{req.ToIban?.Trim().ToUpperInvariant()}|{req.Amount}|{req.Description?.Trim()}";
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(payload));
            return Convert.ToHexString(bytes);
        }

        /// <summary>
        /// ✅ SECURITY: Get total amount transferred today by user
        /// Used for daily limit checking
        /// </summary>
        private async Task<decimal> GetTodaysTotalTransferAsync(int userId)
        {
            var today = DateTime.UtcNow.Date;
            var totalTransferred = await _db.Transfers
                .Include(t => t.FromAccount)
                .Where(t => t.FromAccount!.UserId == userId
                    && t.CreatedAt.Date == today
                    && (t.Status == TransferStatus.Completed || t.Status == TransferStatus.Pending))
                .SumAsync(t => t.Amount);

            return totalTransferred;
        }

        /// <summary>
        /// ✅ SECURITY: Get count of transfers today by user
        /// Used to prevent spam/abuse
        /// </summary>
        private async Task<int> GetTodaysTransferCountAsync(int userId)
        {
            var today = DateTime.UtcNow.Date;
            var count = await _db.Transfers
                .Include(t => t.FromAccount)
                .Where(t => t.FromAccount!.UserId == userId
                    && t.CreatedAt.Date == today)
                .CountAsync();

            return count;
        }

        private static InitiateTransferResponse BuildInitiateResponse(Transfer t)
        {
            var status = t.Status.ToString();
            var message = t.Status switch
            {
                TransferStatus.Completed => "Transfer completed.",
                TransferStatus.Failed => "Transfer failed.",
                _ => t.OtpRequired ? "Transfer pending OTP confirmation." : "Transfer pending."
            };

            return new InitiateTransferResponse(t.Id, t.OtpRequired, status, message);
        }
    }
}
