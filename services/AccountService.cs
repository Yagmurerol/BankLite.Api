using BankLite.Api.Data;
using BankLite.Api.Dtos;
using BankLite.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BankLite.Api.Services
{
    public class AccountService
    {
        private const int MaxOpenAccounts = 10;
        private readonly BankLiteDbContext _db;
        private readonly bool _allowInitialDeposit;

        public AccountService(BankLiteDbContext db, IConfiguration cfg)
        {
            _db = db;
            _allowInitialDeposit = cfg.GetValue<bool>("Demo:AllowInitialDeposit");
        }

        public Task<List<AccountResponse>> ListAsync(int userId)
            => _db.Accounts
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.Id)
                .Select(a => new AccountResponse(a.Id, a.Name, a.Iban, a.Currency, a.Balance, a.IsClosed))
                .ToListAsync();

        public async Task<AccountResponse> CreateAsync(int userId, CreateAccountRequest req)
        {
            // Gerçek bankada para "yazılarak" oluşmaz. Yalnızca demo ayarı açıksa başlangıç bakiyesi verilir.
            if (req.InitialDeposit != 0 && !_allowInitialDeposit)
                throw new BusinessException("Başlangıç bakiyesi bu ortamda kapalı.");

            if (await _db.Accounts.CountAsync(a => a.UserId == userId && !a.IsClosed) >= MaxOpenAccounts)
                throw new BusinessException($"En fazla {MaxOpenAccounts} açık hesabınız olabilir.");

            var account = new Account
            {
                UserId = userId,
                Name = req.Name.Trim(),
                Currency = req.Currency,
                Balance = decimal.Round(req.InitialDeposit, 2),
                Iban = IbanGenerator.Generate()
            };
            _db.Accounts.Add(account);
            await _db.SaveChangesAsync();
            return new AccountResponse(account.Id, account.Name, account.Iban, account.Currency, account.Balance, account.IsClosed);
        }

        public async Task CloseAsync(int userId, int accountId)
        {
            await GetOwnedAsync(userId, accountId);

            // Bakiye kontrolü ve kapatma tek komutta: araya para girişi sıkışamaz.
            var closed = await _db.Accounts
                .Where(a => a.Id == accountId && a.UserId == userId && !a.IsClosed && a.Balance == 0)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.IsClosed, true)
                    .SetProperty(a => a.ClosedAt, DateTime.UtcNow));
            if (closed == 0) throw new BusinessException("Hesap zaten kapalı veya bakiyesi sıfır değil.");
        }

        public async Task<Account> GetOwnedAsync(int userId, int accountId)
            => await _db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId && a.UserId == userId)
               ?? throw new NotFoundException("Hesap bulunamadı.");

        public Task<Account?> FindByIbanAsync(string iban)
            => _db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Iban == iban);

        /// <summary>Bakiye yeterliyse düşer. Kontrol ve düşme tek SQL komutudur, bakiye eksiye inemez.</summary>
        public async Task<bool> DebitAsync(int accountId, decimal amount)
            => await _db.Accounts
                .Where(a => a.Id == accountId && !a.IsClosed && a.Balance >= amount)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance - amount)) == 1;

        public async Task<bool> CreditAsync(int accountId, decimal amount)
            => await _db.Accounts
                .Where(a => a.Id == accountId && !a.IsClosed)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.Balance, a => a.Balance + amount)) == 1;
    }
}
