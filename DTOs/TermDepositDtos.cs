using System.ComponentModel.DataAnnotations;

namespace BankLite.Api.Dtos
{
    public record OpenDepositRequest(
        [Range(1, int.MaxValue)] int FromAccountId,
        [Range(1, int.MaxValue)] int PayoutAccountId,
        [Range(typeof(decimal), "100", "10000000", ParseLimitsInInvariantCulture = true)] decimal Principal,
        [Range(30, 3650)] int Days);

    public record DepositResponse(int Id, int FromAccountId, int PayoutAccountId, decimal Principal, decimal Rate,
        DateTime StartDate, DateTime MaturityDate, string Status, decimal? PayoutAmount);
}
