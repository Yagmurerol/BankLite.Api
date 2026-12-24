using System.ComponentModel.DataAnnotations;

namespace BankLite.Api.Dtos
{
    public record InitiateTransferRequest(
        [Range(1, int.MaxValue)] int FromAccountId,
        [Required, StringLength(34, MinimumLength = 15)] string ToIban,
        [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true)] decimal Amount,
        [StringLength(200)] string? Description);

    public record InitiateTransferResponse(int TransferId, bool OtpRequired, string Status);

    public record ConfirmTransferRequest([RegularExpression(@"^\d{6}$")] string? OtpCode = null);

    public record ConfirmTransferResponse(int TransferId, string Status);

    public record TransferResponse(int Id, int FromAccountId, string ToIban, decimal Amount, string? Description, string Status, DateTime CreatedAt);
}
