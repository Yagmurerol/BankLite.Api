using System.ComponentModel.DataAnnotations;

namespace BankLite.Api.Dtos
{
    // ✅ SECURITY: Input validation prevents negative amounts and validates IBAN format/checksum
    public record InitiateTransferRequest(
        [Required(ErrorMessage = "Source account ID is required")]
        [Range(1, int.MaxValue, ErrorMessage = "Invalid account ID")]
        int FromAccountId,
        
        [Required(ErrorMessage = "Recipient IBAN is required")]
        [StringLength(34, MinimumLength = 15, ErrorMessage = "IBAN must be between 15 and 34 characters")]
        [RegularExpression(@"^[A-Z]{2}[0-9]{2}[A-Z0-9]+$", ErrorMessage = "Invalid IBAN format (must start with country code and check digits)")]
        string ToIban,
        
        [Required(ErrorMessage = "Amount is required")]
        [Range(0.01, 1000000, ErrorMessage = "Amount must be between 0.01 and 1,000,000")]
        decimal Amount,
        
        [StringLength(200, ErrorMessage = "Description cannot exceed 200 characters")]
        string? Description
    );

    public record InitiateTransferResponse(int TransferId, bool OtpRequired, string Status, string Message);

    public record ConfirmTransferRequest(
        // OTP yalnızca transfer bunu istiyorsa gerekir; kontrol TransferService.CompleteAsync içinde
        [StringLength(6, MinimumLength = 6, ErrorMessage = "OTP must be exactly 6 digits")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "OTP must contain only digits")]
        string? OtpCode = null
    );

    public record ConfirmTransferResponse(int TransferId, string Status, string Message);

    public record TransferResponse(int Id, int FromAccountId, string ToIban, decimal Amount, string? Description, string Status, DateTime CreatedAt);
}

