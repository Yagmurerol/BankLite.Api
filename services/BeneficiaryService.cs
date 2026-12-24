using BankLite.Api.Data;
using BankLite.Api.Dtos;
using BankLite.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BankLite.Api.Services
{
    public class BeneficiaryService
    {
        private readonly BankLiteDbContext _db;
        private readonly IbanService _iban;

        public BeneficiaryService(BankLiteDbContext db, IbanService iban)
        {
            _db = db;
            _iban = iban;
        }

        public Task<List<BeneficiaryDto>> ListAsync(int userId)
            => _db.Beneficiaries
                .Where(b => b.UserId == userId)
                .OrderBy(b => b.Id)
                .Select(b => new BeneficiaryDto(b.Id, b.Name, b.Iban, b.BankName))
                .ToListAsync();

        public async Task<BeneficiaryDto> AddAsync(int userId, AddBeneficiaryRequest req)
        {
            var iban = _iban.Normalize(req.Iban);
            if (!_iban.IsValidTr(iban)) throw new BusinessException("Geçersiz IBAN.");
            if (await _db.Beneficiaries.AnyAsync(b => b.UserId == userId && b.Iban == iban))
                throw new BusinessException("Bu IBAN zaten kayıtlı.");

            var b = new Beneficiary { UserId = userId, Name = req.Name.Trim(), Iban = iban, BankName = req.BankName.Trim() };
            _db.Beneficiaries.Add(b);
            await _db.SaveChangesAsync();
            return new BeneficiaryDto(b.Id, b.Name, b.Iban, b.BankName);
        }

        public async Task RemoveAsync(int userId, int beneficiaryId)
        {
            if (await _db.Beneficiaries.Where(b => b.Id == beneficiaryId && b.UserId == userId).ExecuteDeleteAsync() == 0)
                throw new NotFoundException();
        }
    }
}
