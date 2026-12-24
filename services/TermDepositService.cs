using BankLite.Api.Data;
using BankLite.Api.Dtos;
using BankLite.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BankLite.Api.Services
{
    public class TermDepositService
    {
        private readonly BankLiteDbContext _db;
        private readonly AccountService _accounts;
        private readonly IConfiguration _cfg;

        public TermDepositService(BankLiteDbContext db, AccountService accounts, IConfiguration cfg)
        {
            _db = db;
            _accounts = accounts;
            _cfg = cfg;
        }

        public async Task<DepositResponse> OpenAsync(int userId, OpenDepositRequest req)
        {
            var from = await _accounts.GetOwnedAsync(userId, req.FromAccountId);
            var payout = await _accounts.GetOwnedAsync(userId, req.PayoutAccountId);
            if (payout.IsClosed) throw new BusinessException("Geri ödeme hesabı kapalı.");
            if (from.Currency != payout.Currency) throw new BusinessException("Hesapların para birimi aynı olmalı.");
            if (decimal.Round(req.Principal, 2) != req.Principal) throw new BusinessException("Tutarda en fazla iki ondalık hane olabilir.");

            // Faizi müşteri değil banka belirler (yıllık oran, 0.35 = %35).
            var rate = _cfg.GetValue<decimal?>($"TermDeposits:AnnualRates:{from.Currency}")
                       ?? throw new BusinessException("Bu para biriminde vadeli hesap açılamıyor.");

            var deposit = new TermDeposit
            {
                UserId = userId,
                FromAccountId = from.Id,
                PayoutAccountId = payout.Id,
                Principal = req.Principal,
                Rate = rate,
                StartDate = DateTime.UtcNow,
                MaturityDate = DateTime.UtcNow.AddDays(req.Days)
            };

            await using var trx = await _db.Database.BeginTransactionAsync();
            if (!await _accounts.DebitAsync(from.Id, req.Principal))
                throw new BusinessException("Bakiye yetersiz veya hesap kapalı.");
            _db.TermDeposits.Add(deposit);
            await _db.SaveChangesAsync();
            await trx.CommitAsync();
            return ToResponse(deposit);
        }

        public async Task<DepositResponse> CloseAsync(int userId, int depositId)
        {
            var deposit = await FindAsync(userId, depositId);
            if (deposit.Status == TermDepositStatus.Closed) return ToResponse(deposit);

            // Vadesinden önce bozulursa yalnızca ana para, vadesinde ana para ve vade boyunca basit faiz ödenir.
            var now = DateTime.UtcNow;
            var days = (decimal)(deposit.MaturityDate - deposit.StartDate).TotalDays;
            var interest = now >= deposit.MaturityDate
                ? decimal.Round(deposit.Principal * deposit.Rate * decimal.Round(days) / 365m, 2, MidpointRounding.ToZero)
                : 0m;
            var amount = deposit.Principal + interest;

            await using var trx = await _db.Database.BeginTransactionAsync();
            var claimed = await _db.TermDeposits
                .Where(d => d.Id == depositId && d.Status == TermDepositStatus.Open)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.Status, TermDepositStatus.Closed)
                    .SetProperty(d => d.ClosedAt, now)
                    .SetProperty(d => d.PayoutAmount, amount));
            if (claimed == 0) throw new BusinessException("Bu vadeli hesap zaten kapatıldı.");
            if (!await _accounts.CreditAsync(deposit.PayoutAccountId, amount))
                throw new BusinessException("Geri ödeme hesabı kapalı.");
            await trx.CommitAsync();

            return ToResponse(await FindAsync(userId, depositId));
        }

        public async Task<List<DepositResponse>> ListAsync(int userId)
            => (await _db.TermDeposits.AsNoTracking().Where(x => x.UserId == userId).OrderByDescending(x => x.StartDate).ToListAsync())
                .Select(ToResponse).ToList();

        private async Task<TermDeposit> FindAsync(int userId, int depositId)
            => await _db.TermDeposits.AsNoTracking().FirstOrDefaultAsync(x => x.Id == depositId && x.UserId == userId)
               ?? throw new NotFoundException("Vadeli hesap bulunamadı.");

        private static DepositResponse ToResponse(TermDeposit d)
            => new(d.Id, d.FromAccountId, d.PayoutAccountId, d.Principal, d.Rate, d.StartDate, d.MaturityDate, d.Status.ToString(), d.PayoutAmount);
    }
}
