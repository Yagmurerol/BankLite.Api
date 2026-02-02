using System.ComponentModel.DataAnnotations;

namespace BankLite.Api.Dtos
{
    /// <summary>
    /// ✅ SECURITY (OWASP A01 - Broken Access Control): Account creation request
    /// IMPORTANT: This DTO intentionally DOES NOT include userId/ownerId fields
    /// This prevents mass assignment attacks where client could create accounts for other users
    /// Account ownership is determined server-side from JWT token (ClaimTypes.NameIdentifier)
    /// </summary>
    // ✅ SECURITY: Input validation for account creation
    public record CreateAccountRequest(
        [Required(ErrorMessage = "Account name is required")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Account name must be between 2 and 100 characters")]
        string Name,
        
        [Required(ErrorMessage = "Currency is required")]
        [RegularExpression(@"^(TRY|USD|EUR|GBP)$", ErrorMessage = "Currency must be TRY, USD, EUR, or GBP")]
        string Currency,
        
        [Required]
        [Range(0, 1000000, ErrorMessage = "Initial deposit must be between 0 and 1,000,000")]
        decimal InitialDeposit
    );

    public record AccountResponse(
        int Id,
        string Name,
        string Iban,
        string Currency,
        decimal Balance,
        bool IsClosed
    );
}
