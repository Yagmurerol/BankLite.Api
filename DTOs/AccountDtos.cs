using System.ComponentModel.DataAnnotations;

namespace BankLite.Api.Dtos
{
    // Kullanıcı kimliği istekte yer almaz; her zaman oturumdan okunur.
    public record CreateAccountRequest(
        [Required, StringLength(100, MinimumLength = 2)] string Name,
        [Required, RegularExpression("^(TRY|USD|EUR|GBP)$")] string Currency,
        [Range(typeof(decimal), "0", "1000000", ParseLimitsInInvariantCulture = true)] decimal InitialDeposit = 0);

    public record AccountResponse(int Id, string Name, string Iban, string Currency, decimal Balance, bool IsClosed);
}
