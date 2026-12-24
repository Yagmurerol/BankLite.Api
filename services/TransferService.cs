using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using BankLite.Api.Data;
using BankLite.Api.Dtos;
using BankLite.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BankLite.Api.Services
{
    /// <summary>
    /// Transfer iki adımlıdır: başlatma yalnızca kayıt açar, para ancak onayda hareket eder.
    /// </summary>
    public class TransferService
    {
        public const string OtpRequiredCode = "otp_required";
        private const int PendingMinutes = 15;
        private const int MaxOtpAttempts = 5;

        private readonly BankLiteDbContext _db;
        private readonly AccountService _accounts;
        private readonly IbanService _iban;
        private readonly AuthService _auth;
        private readonly ReceiptService _receipts;
        private readonly AlertService _alerts;
        private readonly ILogger<TransferService> _logger;
        private readonly decimal _otpThreshold;
        private readonly decimal _otpThresholdForeign;
        private readonly decimal _dailyLimit;

        public TransferService(BankLiteDbContext db, AccountService accounts, IbanService iban, AuthService auth,
            ReceiptService receipts, AlertService alerts, IConfiguration cfg, ILogger<TransferService> logger)
        {
            _db = db;
            _accounts = accounts;
            _iban = iban;
            _auth = auth;
            _receipts = receipts;
            _alerts = alerts;
            _logger = logger;
            _otpThreshold = cfg.GetValue("Transfers:OtpThresholdTry", 5000m);
            _otpThresholdForeign = cfg.GetValue("Transfers:OtpThresholdForeign", 100m);
            _dailyLimit = cfg.GetValue("Transfers:DailyLimit", 100000m);
        }

        public async Task<InitiateTransferResponse> InitiateAsync(int userId, InitiateTransferRequest req, string? idempotencyKey)
        {
            if (idempotencyKey?.Length > 128) throw new BusinessException("Idempotency anahtarı çok uzun.");
            idempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey;

            if (decimal.Round(req.Amount, 2) != req.Amount) throw new BusinessException("Tutarda en fazla iki ondalık hane olabilir.");

            var toIban = _iban.Normalize(req.ToIban);
            if (!_iban.IsValidTr(toIban)) throw new BusinessException("Geçersiz IBAN.");

            var from = await _accounts.GetOwnedAsync(userId, req.FromAccountId);
            var requestHash = BuildRequestHash(req.FromAccountId, toIban, req.Amount, req.Description);

            if (idempotencyKey is not null)
            {
                var existing = await FindByKeyAsync(from.Id, idempotencyKey);
                if (existing is not null) return Replay(existing, requestHash);
            }

            if (from.IsClosed) throw new BusinessException("Hesap kapalı.");
            if (from.Balance < req.Amount) throw new BusinessException("Yetersiz bakiye.");

            var to = await _accounts.FindByIbanAsync(toIban);
            if (to is null || to.IsClosed || to.Currency != from.Currency)
                throw new BusinessException("Bu alıcıya transfer yapılamıyor.");
            if (to.Id == from.Id) throw new BusinessException("Aynı hesaba transfer yapılamaz.");

            var transfer = new Transfer
            {
                FromAccountId = from.Id,
                ToIban = toIban,
                Amount = req.Amount,
                Description = req.Description?.Trim(),
                IdempotencyKey = idempotencyKey,
                RequestHash = requestHash,
                OtpRequired = NeedsOtp(from.Currency, req.Amount, await SentTodayAsync(userId, from.Currency)),
                PendingExpiresAt = DateTime.UtcNow.AddMinutes(PendingMinutes)
            };

            _db.Transfers.Add(transfer);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException) when (idempotencyKey is not null)
            {
                // Aynı anahtarla eşzamanlı ikinci istek: benzersiz indeks ikinciyi durdurur.
                _db.Entry(transfer).State = EntityState.Detached;
                var existing = await FindByKeyAsync(from.Id, idempotencyKey);
                if (existing is null) throw;
                return Replay(existing, requestHash);
            }

            return ToInitiateResponse(transfer);
        }

        public async Task<Transfer> CompleteAsync(int userId, int transferId, string? code)
        {
            var transfer = await GetOwnedAsync(userId, transferId);
            var from = transfer.FromAccount!;

            if (transfer.Status == TransferStatus.Completed) return transfer;
            if (transfer.Status != TransferStatus.Pending) throw new BusinessException("Bu transfer artık onaylanamaz.");
            if (transfer.PendingExpiresAt < DateTime.UtcNow)
            {
                await SetStatusAsync(transferId, TransferStatus.Expired);
                throw new BusinessException("Transferin süresi doldu. Yeniden başlatın.");
            }

            var verified = false;
            if (transfer.OtpRequired || NeedsOtp(from.Currency, transfer.Amount, await SentTodayAsync(userId, from.Currency)))
            {
                await RequireOtpAsync(userId, transferId, code);
                verified = true;
            }

            var to = await _accounts.FindByIbanAsync(transfer.ToIban);
            if (to is null) throw new BusinessException("Bu alıcıya transfer yapılamıyor.");

            string? failure = null;
            await using (var trx = await _db.Database.BeginTransactionAsync())
            {
                // Kullanıcı satırını kilitler: aynı kullanıcının onayları sıraya girer, günlük limit aşılamaz.
                await _db.Users.Where(u => u.Id == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.SessionVersion, u => u.SessionVersion));

                var sentToday = await SentTodayAsync(userId, from.Currency);
                if (sentToday + transfer.Amount > _dailyLimit)
                    failure = "Günlük transfer limitiniz aşılıyor.";
                else if (!verified && NeedsOtp(from.Currency, transfer.Amount, sentToday))
                    throw OtpRequired();

                // Yalnızca bekleyen transfer tamamlanır; iki eşzamanlı onaydan biri 0 satır günceller.
                var claimed = failure is null && await _db.Transfers
                    .Where(t => t.Id == transferId && t.Status == TransferStatus.Pending)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(t => t.Status, TransferStatus.Completed)
                        .SetProperty(t => t.OtpVerified, verified)
                        .SetProperty(t => t.CompletedAt, DateTime.UtcNow)) == 1;

                if (failure is null && !claimed) throw new BusinessException("Bu transfer zaten işlendi.");

                if (claimed)
                {
                    // Hesaplar hep küçük Id'den büyüğe kilitlenir; karşılıklı transferler birbirini kilitlemez.
                    var debitFirst = from.Id < to.Id;
                    var ok = debitFirst
                        ? await _accounts.DebitAsync(from.Id, transfer.Amount) && await _accounts.CreditAsync(to.Id, transfer.Amount)
                        : await _accounts.CreditAsync(to.Id, transfer.Amount) && await _accounts.DebitAsync(from.Id, transfer.Amount);
                    if (!ok) failure = "Bakiye yetersiz veya hesaplardan biri kapalı.";
                }

                if (failure is null)
                {
                    transfer = await _db.Transfers.AsNoTracking().FirstAsync(t => t.Id == transferId);
                    await _receipts.CreateForTransferAsync(transfer);
                    var balance = await _db.Accounts.Where(a => a.Id == from.Id).Select(a => a.Balance).FirstAsync();
                    await _alerts.CreateTransferAlertAsync(userId, transfer.Amount, from.Currency, transfer.ToIban, balance);
                    await trx.CommitAsync();
                }
                else
                {
                    await trx.RollbackAsync();
                }
            }

            if (failure is not null)
            {
                await SetStatusAsync(transferId, TransferStatus.Failed);
                throw new BusinessException(failure);
            }

            _logger.LogInformation("Transfer tamamlandı {TransferId} {UserId}", transferId, userId);
            return transfer;
        }

        public Task<List<TransferResponse>> ListAsync(int userId)
            => _db.Transfers
                .Where(t => t.FromAccount!.UserId == userId)
                .OrderByDescending(t => t.CreatedAt)
                .Take(200)
                .Select(t => new TransferResponse(t.Id, t.FromAccountId, t.ToIban, t.Amount, t.Description, t.Status.ToString(), t.CreatedAt))
                .ToListAsync();

        public async Task<Transfer> GetOwnedAsync(int userId, int transferId)
            => await _db.Transfers.AsNoTracking().Include(t => t.FromAccount)
                   .FirstOrDefaultAsync(t => t.Id == transferId && t.FromAccount!.UserId == userId)
               ?? throw new NotFoundException("Transfer bulunamadı.");

        private bool NeedsOtp(string currency, decimal amount, decimal sentToday)
            => sentToday + amount >= (currency == "TRY" ? _otpThreshold : _otpThresholdForeign);

        private static BusinessException OtpRequired()
            => new("Bu transfer için doğrulama uygulamanızdaki 6 haneli kod gerekiyor.", OtpRequiredCode);

        private async Task RequireOtpAsync(int userId, int transferId, string? code)
        {
            if (!await _db.Users.AnyAsync(u => u.Id == userId && u.TwoFactorEnabled))
                throw new BusinessException("Bu tutar için önce Ayarlar'dan iki adımlı doğrulamayı açın.", "2fa_setup_required");
            if (string.IsNullOrEmpty(code)) throw OtpRequired();
            if (await _auth.VerifyTotpAsync(userId, code)) return;

            await _db.Transfers.Where(t => t.Id == transferId)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.OtpFailedAttempts, t => t.OtpFailedAttempts + 1));
            var cancelled = await _db.Transfers
                .Where(t => t.Id == transferId && t.Status == TransferStatus.Pending && t.OtpFailedAttempts >= MaxOtpAttempts)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TransferStatus.Failed));
            throw new BusinessException(cancelled == 1 ? "Çok fazla hatalı kod girildi, transfer iptal edildi." : "Kod hatalı veya daha önce kullanılmış.");
        }

        private async Task<decimal> SentTodayAsync(int userId, string currency)
        {
            var today = DateTime.UtcNow.Date;
            return await _db.Transfers
                .Where(t => t.FromAccount!.UserId == userId && t.FromAccount.Currency == currency
                            && t.Status == TransferStatus.Completed && t.CompletedAt >= today)
                .SumAsync(t => (decimal?)t.Amount) ?? 0m;
        }

        private Task SetStatusAsync(int transferId, TransferStatus status)
            => _db.Transfers.Where(t => t.Id == transferId && t.Status == TransferStatus.Pending)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, status));

        private Task<Transfer?> FindByKeyAsync(int fromAccountId, string key)
            => _db.Transfers.AsNoTracking().FirstOrDefaultAsync(t => t.FromAccountId == fromAccountId && t.IdempotencyKey == key);

        private static InitiateTransferResponse Replay(Transfer existing, string requestHash)
            => existing.RequestHash == requestHash
                ? ToInitiateResponse(existing)
                : throw new BusinessException("Bu idempotency anahtarı farklı bir transferde kullanılmış.");

        private static InitiateTransferResponse ToInitiateResponse(Transfer t)
            => new(t.Id, t.OtpRequired, t.Status.ToString());

        private static string BuildRequestHash(int fromAccountId, string toIban, decimal amount, string? description)
        {
            var payload = $"{fromAccountId}|{toIban}|{amount.ToString("F2", CultureInfo.InvariantCulture)}|{description?.Trim()}";
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        }
    }
}
